using System;
using System.Collections.Generic;
using HarmonyLib;
using Hazel;
using CacaAoFantasma.Core.GhostHunt;
using UnityEngine;

namespace CacaAoFantasma.GhostHunt
{
    /// <summary>
    /// Lado do CLIENTE (inclusive o host como jogador): o que este jogador sabe da própria função, efeitos recebidos
    /// e envio de pedidos ao host. As recargas mostradas aqui são só visuais; quem decide é o host (GhostHost).
    /// </summary>
    internal static class GhostLocal
    {
        public sealed class AssignData
        {
            public bool AllowSabotage;
            public float Flicker, Sabotage, Doors, MarkBody, Haunt;

            public static AssignData FromConfig() => new AssignData
            {
                AllowSabotage = GhostConfig.AllowSabotage.Value,
                Flicker = GhostConfig.FlickerCooldown.Value,
                Sabotage = GhostConfig.SabotageCooldown.Value,
                Doors = GhostConfig.DoorsCooldown.Value,
                MarkBody = GhostConfig.MarkBodyCooldown.Value,
                Haunt = GhostConfig.HauntCooldown.Value,
            };

            public void Write(MessageWriter w)
            {
                w.Write(AllowSabotage); w.Write(Flicker); w.Write(Sabotage); w.Write(Doors); w.Write(MarkBody); w.Write(Haunt);
            }

            public static AssignData Read(MessageReader r) => new AssignData
            {
                AllowSabotage = r.ReadBoolean(), Flicker = r.ReadSingle(), Sabotage = r.ReadSingle(),
                Doors = r.ReadSingle(), MarkBody = r.ReadSingle(), Haunt = r.ReadSingle(),
            };

            public float MaxOf(GhostAbility a)
            {
                switch (a)
                {
                    case GhostAbility.Flicker: return Flicker;
                    case GhostAbility.Sabotage: return Sabotage;
                    case GhostAbility.Doors: return Doors;
                    case GhostAbility.MarkBody: return MarkBody;
                    case GhostAbility.Haunt: return Haunt;
                    default: return 1f;
                }
            }
        }

        public static bool IsGhostHunter;
        public static bool Blocked;
        public static bool MessageUsed;
        public static AssignData Settings;
        private static readonly Dictionary<GhostAbility, float> ReadyAt = new Dictionary<GhostAbility, float>();
        private static readonly HashSet<GhostAbility> Pending = new HashSet<GhostAbility>();
        private static uint _nonce = (uint)Environment.TickCount;

        // efeitos recebidos
        private static float _flickerStart = -1f, _flickerDuration;
        private static float _hauntUntil = -1f, _savedSpeed;
        private static PlayerPhysics _hauntedPhysics;

        public static bool Active
        {
            get
            {
                var lp = PlayerControl.LocalPlayer;
                return IsGhostHunter && !Blocked && lp != null && lp.Data != null && lp.Data.IsDead
                       && GhostHost.GameRunning && !GhostHost.MeetingActive;
            }
        }

        public static void Reset()
        {
            IsGhostHunter = Blocked = MessageUsed = false;
            Settings = null;
            ReadyAt.Clear();
            Pending.Clear();
            _flickerStart = -1f;
            EndHaunt();
            SpiritChat.Cancel();
        }

        public static float Remaining(GhostAbility a) => ReadyAt.TryGetValue(a, out var t) ? Math.Max(0f, t - Time.time) : 0f;
        public static bool IsPending(GhostAbility a) => Pending.Contains(a);

        public static void Notify(string text)
        {
            var hud = HudManager.Instance;
            if (hud != null && hud.Notifier != null) hud.Notifier.AddDisconnectMessage(text);
            CacaAoFantasmaPlugin.Logger.LogInfo("[Caça ao Fantasma] " + text);
        }

        // ---------- pedidos ao host ----------

        /// Pede uma habilidade ao host. Speak: stage 0 = pedir lista de destinatários, 1 = enviar (recipient + text).
        public static void Request(GhostAbility ability, byte stage = 0, byte recipient = 0, string text = null, byte system = 0)
        {
            var lp = PlayerControl.LocalPlayer;
            var c = AmongUsClient.Instance;
            if (lp == null || c == null) return;
            if (!c.AmHost && !GhostNet.HostHasMod) { Notify("O anfitrião não tem o mod: habilidades indisponíveis."); return; }
            uint nonce = ++_nonce;
            Pending.Add(ability);
            if (c.AmHost) { GhostHost.Handle(lp, ability, nonce, stage, recipient, text, system); return; }
            var w = GhostNet.Start(GhostRpc.Request, c.HostId);
            w.Write((byte)ability); w.Write(nonce);
            if (ability == GhostAbility.Speak) { w.Write(stage); if (stage == 1) { w.Write(recipient); w.Write(text ?? ""); } }
            else if (ability == GhostAbility.Sabotage) w.Write(system);
            GhostNet.Finish(w);
        }

        // ---------- mensagens do host ----------

        public static void OnAssign(AssignData data)
        {
            IsGhostHunter = true;
            Settings = data;
            Notify("Você é o CAÇA AO FANTASMA! Ao morrer, ajude os tripulantes com seus botões.");
        }

        public static void OnResult(byte ability, byte reject, float remaining, string message)
        {
            var a = (GhostAbility)ability;
            var rj = (GhostReject)reject;
            Pending.Remove(a);
            if (remaining > 0f) ReadyAt[a] = Time.time + remaining;
            if (rj == GhostReject.None && a == GhostAbility.Speak) MessageUsed = true;
            if (rj == GhostReject.AlreadyUsed) MessageUsed = true;
            if (rj == GhostReject.Blocked || (message != null && message.Contains("BLOQUEADAS"))) Blocked = true;
            if (rj == GhostReject.NotGhostHunter) IsGhostHunter = false;
            Notify(message);
        }

        public static void OnTargets(List<byte> ids)
        {
            Pending.Remove(GhostAbility.Speak);
            if (ids.Count == 0) { Notify("Nenhum tripulante vivo disponível."); return; }
            PlayerPicker.Open(ids, SpiritChat.Begin);
        }

        public static void OnSpiritMessage(string text)
        {
            Notify("Você recebeu uma mensagem espiritual!");
            var hud = HudManager.Instance;
            if (hud != null && hud.Chat != null) hud.Chat.AddChatWarning(text);
        }

        public static void OnBodyMarked(byte bodyId, byte room)
        {
            var info = GameData.Instance != null ? GameData.Instance.GetPlayerById(bodyId) : null;
            string name = info != null ? info.PlayerName : "alguém";
            Notify($"Um espírito sinalizou o corpo de {name} ({GhostHost.RoomName(room)}).");
            foreach (var body in UnityEngine.Object.FindObjectsOfType<DeadBody>())
            {
                if (body == null || body.ParentId != bodyId || body.bodyRenderers == null) continue;
                foreach (var sr in body.bodyRenderers) if (sr != null) sr.color = new Color(1f, 0.95f, 0.35f, 1f);
            }
        }

        public static void OnFlicker(float duration)
        {
            _flickerStart = Time.time;
            _flickerDuration = duration;
            Notify("Um espírito está mexendo nas suas luzes...");
        }

        public static void OnHaunt(float duration, float speedMultiplier)
        {
            var lp = PlayerControl.LocalPlayer;
            if (lp == null || lp.MyPhysics == null) return;
            if (_hauntUntil < 0f)
            {
                _hauntedPhysics = lp.MyPhysics;
                _savedSpeed = _hauntedPhysics.Speed;
                _hauntedPhysics.Speed = _savedSpeed * Mathf.Clamp(speedMultiplier, 0.2f, 1f);
            }
            _hauntUntil = Time.time + duration;
            Notify("Você está sendo assombrado!");
        }

        private static void EndHaunt()
        {
            if (_hauntUntil >= 0f && _hauntedPhysics != null) _hauntedPhysics.Speed = _savedSpeed;
            _hauntUntil = -1f;
            _hauntedPhysics = null;
        }

        /// Fator aplicado ao raio de luz do jogador local (1 = normal).
        public static float LightFactor()
        {
            if (_flickerStart < 0f) return 1f;
            float elapsed = Time.time - _flickerStart;
            if (elapsed >= _flickerDuration || GhostHost.MeetingActive) { _flickerStart = -1f; return 1f; }
            return FlickerCurve.Factor(elapsed, _flickerDuration);
        }

        public static void Tick(float now)
        {
            if (!GhostHost.GameRunning) { if (IsGhostHunter || _hauntUntil >= 0f || _flickerStart >= 0f) Reset(); return; }
            if (_hauntUntil >= 0f && (now >= _hauntUntil || GhostHost.MeetingActive)) EndHaunt();
            if (GhostHost.MeetingActive) SpiritChat.Cancel();
        }
    }

    /// <summary>
    /// PISCAR LUZ: reduz SÓ o raio de luz do jogador local enquanto o efeito estiver ativo. O efeito só é ligado no
    /// cliente do impostor (o host só o envia para impostores), então a visão dos tripulantes nunca muda.
    /// </summary>
    [HarmonyPatch(typeof(ShipStatus), "CalculateLightRadius")]
    internal static class LightRadiusPatch
    {
        public static void Postfix(NetworkedPlayerInfo player, ref float __result)
        {
            var lp = PlayerControl.LocalPlayer;
            if (player == null || lp == null || player.PlayerId != lp.PlayerId) return;
            float f = GhostLocal.LightFactor();
            if (f < 1f) __result *= f;
        }
    }
}
