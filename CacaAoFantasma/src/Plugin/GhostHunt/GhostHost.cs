using System;
using System.Collections.Generic;
using Hazel;
using InnerNet;
using CacaAoFantasma.Core.GhostHunt;
using UnityEngine;

namespace CacaAoFantasma.GhostHunt
{
    /// <summary>
    /// Lado do HOST: sorteia a função, valida TODO pedido do fantasma (GhostHuntState + regras) e executa.
    /// Nada que um cliente mande é aplicado sem passar por aqui.
    /// </summary>
    internal static class GhostHost
    {
        public static readonly GhostHuntState State = new GhostHuntState();
        private static readonly System.Random Rng = new System.Random();
        private static bool _assigned;
        private static float _shipSeenAt = -1f;

        private const float DoorRange = 4f, BodyRange = 3f, HauntRange = 2.5f;

        public static bool GameRunning =>
            ShipStatus.Instance != null && LobbyBehaviour.Instance == null && AmongUsClient.Instance != null
            && AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started;

        public static bool MeetingActive => MeetingHud.Instance != null || ExileController.Instance != null;

        public static void Tick(float now)
        {
            if (AmongUsClient.Instance == null || !AmongUsClient.Instance.AmHost) return;
            if (!GameRunning)
            {
                if (_assigned) { State.Reset(); _assigned = false; }
                _shipSeenAt = -1f;
                return;
            }
            if (_assigned) return;
            if (_shipSeenAt < 0f) _shipSeenAt = now;
            if (now - _shipSeenAt < 3f) return; // dá tempo do jogo distribuir os papéis
            _assigned = true;
            State.Reset();
            if (!GhostConfig.Enabled.Value) return;

            var candidates = new List<byte>();
            foreach (var pc in PlayerControl.AllPlayerControls)
            {
                var d = pc != null ? pc.Data : null;
                if (d == null || d.Disconnected || d.Role == null || d.Role.IsImpostor) continue;
                if (GhostNet.IsModded(pc)) candidates.Add(pc.PlayerId);
            }
            foreach (var id in GhostAssignment.Pick(candidates, GhostConfig.Count.Value, GhostConfig.Chance.Value, Rng))
            {
                State.Assign(id);
                var pc = PlayerById(id);
                var data = GhostLocal.AssignData.FromConfig();
                GhostNet.SendTo(pc, GhostRpc.Assign, data.Write, () => GhostLocal.OnAssign(data));
                CacaAoFantasmaPlugin.Logger.LogInfo($"Caça ao Fantasma: {pc?.Data?.PlayerName} ({id}).");
            }
        }

        public static PlayerControl PlayerById(byte id)
        {
            foreach (var pc in PlayerControl.AllPlayerControls) if (pc != null && pc.PlayerId == id) return pc;
            return null;
        }

        private static float CooldownOf(GhostAbility a)
        {
            switch (a)
            {
                case GhostAbility.Flicker: return GhostConfig.FlickerCooldown.Value;
                case GhostAbility.Sabotage: return GhostConfig.SabotageCooldown.Value;
                case GhostAbility.Doors: return GhostConfig.DoorsCooldown.Value;
                case GhostAbility.MarkBody: return GhostConfig.MarkBodyCooldown.Value;
                case GhostAbility.Haunt: return GhostConfig.HauntCooldown.Value;
                default: return 0f;
            }
        }

        // ---------- pedidos ----------

        /// Formato: byte habilidade, uint nonce, [payload]. Speak: byte etapa (0 = pedir lista, 1 = enviar), etapa 1: byte destinatário, string texto.
        /// Sabotage: byte SystemTypes.
        public static void HandleRequest(PlayerControl sender, MessageReader r)
        {
            var ability = (GhostAbility)r.ReadByte();
            uint nonce = r.ReadUInt32();
            byte stage = 0, recipient = 0, system = 0; string text = null;
            if (ability == GhostAbility.Speak) { stage = r.ReadByte(); if (stage == 1) { recipient = r.ReadByte(); text = r.ReadString(); } }
            else if (ability == GhostAbility.Sabotage) system = r.ReadByte();
            Handle(sender, ability, nonce, stage, recipient, text, system);
        }

        public static void Handle(PlayerControl sender, GhostAbility ability, uint nonce, byte stage, byte recipient, string text, byte system)
        {
            if (sender == null || sender.Data == null) return;
            byte id = sender.PlayerId;
            float now = Time.time;
            var ctx = new GhostContext(GameRunning, MeetingActive, sender.Data.IsDead, now);

            if (!State.RegisterNonce(id, nonce))
            {
                // Repetição do mesmo pedido: não executa de novo (se nem é fantasma, responde a recusa real).
                Reply(sender, ability, State.IsGhostHunter(id) ? GhostReject.Duplicate : GhostReject.NotGhostHunter, 0f, null);
                return;
            }

            var reject = State.CheckAbility(id, ability, ctx);
            if (reject != GhostReject.None)
            {
                Reply(sender, ability, reject, (float)State.Remaining(id, ability, now), null);
                return;
            }

            string ok;
            switch (ability)
            {
                case GhostAbility.Speak:
                    if (stage == 0) { SendTargets(sender); return; }
                    reject = DoSpeak(sender, recipient, text, out ok); break;
                case GhostAbility.Flicker: reject = DoFlicker(out ok); break;
                case GhostAbility.Sabotage: reject = DoSabotage(sender, system, out ok); break;
                case GhostAbility.Doors: reject = DoDoors(sender, out ok); break;
                case GhostAbility.MarkBody: reject = DoMarkBody(sender, out ok); break;
                case GhostAbility.Haunt: reject = DoHaunt(sender, out ok); break;
                default: return;
            }
            if (reject == GhostReject.None) State.Consume(id, ability, now, CooldownOf(ability));
            Reply(sender, ability, reject, (float)State.Remaining(id, ability, now), ok);
        }

        private static void Reply(PlayerControl to, GhostAbility a, GhostReject reject, float remaining, string message)
        {
            string msg = message ?? GhostRejectText.Of(reject);
            GhostNet.SendTo(to, GhostRpc.Result,
                w => { w.Write((byte)a); w.Write((byte)reject); w.Write(remaining); w.Write(msg); },
                () => GhostLocal.OnResult((byte)a, (byte)reject, remaining, msg));
        }

        private static RecipientInfo InfoOf(PlayerControl pc)
        {
            var d = pc != null ? pc.Data : null;
            if (d == null) return new RecipientInfo(255, false, false, false);
            return new RecipientInfo(d.PlayerId, !d.IsDead, !d.Disconnected, d.Role != null && d.Role.IsImpostor);
        }

        private static void SendTargets(PlayerControl sender)
        {
            var ids = new List<byte>();
            foreach (var pc in PlayerControl.AllPlayerControls)
                if (pc != null && pc.PlayerId != sender.PlayerId && InfoOf(pc).Valid) ids.Add(pc.PlayerId);
            GhostNet.SendTo(sender, GhostRpc.Targets,
                w => { w.Write((byte)ids.Count); foreach (var i in ids) w.Write(i); },
                () => GhostLocal.OnTargets(ids));
        }

        private static GhostReject DoSpeak(PlayerControl sender, byte recipientId, string text, out string ok)
        {
            ok = null;
            var target = PlayerById(recipientId);
            var impostors = new List<NamedPlayer>();
            foreach (var pc in PlayerControl.AllPlayerControls)
            {
                var d = pc != null ? pc.Data : null;
                if (d != null && d.Role != null && d.Role.IsImpostor) impostors.Add(new NamedPlayer(d.PlayerId, d.PlayerName));
            }
            var res = SpiritMessage.Evaluate(text, InfoOf(target), impostors, State);
            if (!res.Accepted) return res.Reject;

            string shown = "[MENSAGEM ESPIRITUAL] " + res.FinalText;
            bool delivered = GhostNet.SendTo(target, GhostRpc.SpiritMessage, w => w.Write(shown), () => GhostLocal.OnSpiritMessage(shown));
            if (!delivered)
            {
                // Destinatário sem o mod: chat normal do jogo, privado (só para ele), enviado pelo host.
                // Só com o host vivo: o cliente do jogo pode esconder chat de jogador morto para quem está vivo.
                var host = PlayerControl.LocalPlayer;
                if (host == null || host.Data == null || host.Data.IsDead) return GhostReject.RecipientUnreachable;
                GhostNet.SendVanillaChatTo(target.OwnerId, shown);
            }
            State.RegisterDelivery(recipientId, res.FinalText);
            if (res.BlockAbilities) State.Block(sender.PlayerId);
            ok = res.Censored
                ? "Mensagem entregue com os nomes dos impostores trocados por \"*\". Você citou 2+ impostores: habilidades BLOQUEADAS."
                : $"Mensagem entregue a {target.Data.PlayerName}.";
            CacaAoFantasmaPlugin.Logger.LogInfo($"Mensagem espiritual {sender.PlayerId} → {recipientId} (impostores citados: {res.ImpostorsNamed}).");
            return GhostReject.None;
        }

        private static GhostReject DoFlicker(out string ok)
        {
            ok = "As luzes dos impostores estão piscando.";
            float dur = GhostConfig.FlickerDuration.Value;
            foreach (var pc in PlayerControl.AllPlayerControls)
            {
                var d = pc != null ? pc.Data : null;
                if (d == null || d.IsDead || d.Disconnected || d.Role == null || !d.Role.IsImpostor) continue;
                GhostNet.SendTo(pc, GhostRpc.Flicker, w => w.Write(dur), () => GhostLocal.OnFlicker(dur));
            }
            return GhostReject.None;
        }

        // ---------- sabotagem / portas ----------

        public static bool MapHasActivatable(byte systemId)
        {
            var ship = ShipStatus.Instance;
            if (ship == null || ship.Systems == null) return false;
            var key = (SystemTypes)systemId;
            if (!ship.Systems.ContainsKey(key)) return false;
            var sys = ship.Systems[key];
            return sys != null && sys.TryCast<IActivatable>() != null;
        }

        private static SabotageSystemType SabotageSystem()
        {
            var ship = ShipStatus.Instance;
            if (ship == null || !ship.Systems.ContainsKey(SystemTypes.Sabotage)) return null;
            return ship.Systems[SystemTypes.Sabotage].TryCast<SabotageSystemType>();
        }

        private static GhostReject DoSabotage(PlayerControl sender, byte systemId, out string ok)
        {
            ok = null;
            if (!GhostConfig.AllowSabotage.Value) return GhostReject.Disabled;
            var sab = SabotageSystem();
            if (sab == null) return GhostReject.SabotageUnavailable;
            var reject = SabotageRules.Check(systemId, MapHasActivatable, sab.AnyActive, sab.Timer);
            if (reject != GhostReject.None) return reject;

            // Mesmo caminho que o host usa quando um impostor sabota: ShipStatus.UpdateSystem(Sabotage, jogador, sistema).
            ShipStatus.Instance.UpdateSystem(SystemTypes.Sabotage, sender, systemId);
            if (!sab.AnyActive) return GhostReject.GameRejected; // o jogo não ativou: não conta como uso
            ok = "Sabotagem ativada.";
            return GhostReject.None;
        }

        private static GhostReject DoDoors(PlayerControl sender, out string ok)
        {
            ok = null;
            var ship = ShipStatus.Instance;
            if (ship.AllDoors == null || ship.AllDoors.Length == 0) return GhostReject.SabotageUnavailable;
            Vector2 pos = sender.GetTruePosition();
            OpenableDoor best = null; float bestDist = DoorRange;
            foreach (var door in ship.AllDoors)
            {
                if (door == null) continue;
                float dist = Vector2.Distance(pos, door.transform.position);
                if (dist < bestDist) { bestDist = dist; best = door; }
            }
            if (best == null) return GhostReject.NoTarget;
            if (ship.Systems.ContainsKey(SystemTypes.Doors))
            {
                var doors = ship.Systems[SystemTypes.Doors].TryCast<DoorsSystemType>();
                if (doors != null && doors.GetTimer(best.Room) > 0f) return GhostReject.DoorsCooldown;
            }
            ship.RpcCloseDoorsOfType(best.Room);
            ok = "Portas fechadas: " + RoomName((byte)best.Room) + ".";
            return GhostReject.None;
        }

        public static string RoomName(byte room)
        {
            if (room == 255) return "local desconhecido";
            try { return DestroyableSingleton<TranslationController>.Instance.GetString((SystemTypes)room); }
            catch (Exception) { return ((SystemTypes)room).ToString(); }
        }

        private static byte RoomAt(Vector2 pos)
        {
            var ship = ShipStatus.Instance;
            if (ship == null || ship.AllRooms == null) return 255;
            foreach (var room in ship.AllRooms)
                if (room != null && room.roomArea != null && room.roomArea.OverlapPoint(pos)) return (byte)room.RoomId;
            return 255;
        }

        // ---------- corpo / assombração ----------

        private static GhostReject DoMarkBody(PlayerControl sender, out string ok)
        {
            ok = null;
            Vector2 pos = sender.GetTruePosition();
            DeadBody best = null; float bestDist = BodyRange;
            foreach (var body in UnityEngine.Object.FindObjectsOfType<DeadBody>())
            {
                if (body == null || body.Reported) continue;
                float dist = Vector2.Distance(pos, body.TruePosition);
                if (dist < bestDist) { bestDist = dist; best = body; }
            }
            if (best == null) return GhostReject.NoTarget;
            byte bodyId = best.ParentId, room = RoomAt(best.TruePosition);
            foreach (var pc in PlayerControl.AllPlayerControls)
            {
                var info = InfoOf(pc);
                if (!info.Valid) continue; // só tripulantes vivos recebem o aviso
                GhostNet.SendTo(pc, GhostRpc.BodyMarked, w => { w.Write(bodyId); w.Write(room); }, () => GhostLocal.OnBodyMarked(bodyId, room));
            }
            ok = "Corpo sinalizado para os tripulantes vivos.";
            return GhostReject.None;
        }

        private static GhostReject DoHaunt(PlayerControl sender, out string ok)
        {
            ok = null;
            Vector2 pos = sender.GetTruePosition();
            PlayerControl best = null; float bestDist = HauntRange;
            foreach (var pc in PlayerControl.AllPlayerControls)
            {
                var d = pc != null ? pc.Data : null;
                if (d == null || d.IsDead || d.Disconnected || pc.PlayerId == sender.PlayerId) continue;
                float dist = Vector2.Distance(pos, pc.GetTruePosition());
                if (dist < bestDist) { bestDist = dist; best = pc; }
            }
            if (best == null) return GhostReject.NoTarget;
            // Só impostores sofrem o efeito; o fantasma recebe a mesma resposta nos dois casos (não revela o papel).
            if (best.Data.Role != null && best.Data.Role.IsImpostor)
            {
                float dur = GhostConfig.HauntDuration.Value, mul = GhostConfig.HauntSpeedMultiplier.Value;
                GhostNet.SendTo(best, GhostRpc.Haunt, w => { w.Write(dur); w.Write(mul); }, () => GhostLocal.OnHaunt(dur, mul));
            }
            ok = "Assombração lançada em " + best.Data.PlayerName + ".";
            return GhostReject.None;
        }
    }
}
