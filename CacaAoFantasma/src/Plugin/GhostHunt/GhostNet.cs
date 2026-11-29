using System;
using System.Collections.Generic;
using HarmonyLib;
using Hazel;
using InnerNet;

namespace CacaAoFantasma.GhostHunt
{
    /// <summary>
    /// IDs das RPCs do mod (fora da faixa do jogo: RpcCalls vai até 67 no GameLibs 2026.9.29).
    /// Toda RPC do mod é DIRECIONADA (targetClientId) e só vai para quem respondeu ao handshake — clientes sem o mod
    /// nunca recebem uma RPC desconhecida. A única coisa enviada a clientes sem o mod é chat normal (RpcCalls.SendChat).
    /// </summary>
    internal enum GhostRpc : byte
    {
        Handshake = 210,     // cliente → host : string versão
        HandshakeAck = 211,  // host → cliente : string versão
        Assign = 212,        // host → fantasma: configuração da função
        Request = 213,       // fantasma → host: pedido de habilidade
        Result = 214,        // host → fantasma: resultado
        Targets = 215,       // host → fantasma: destinatários válidos do FALAR
        SpiritMessage = 216, // host → destinatário: mensagem espiritual
        Flicker = 217,       // host → impostor : luz piscando
        Haunt = 218,         // host → impostor : assombração
        BodyMarked = 219,    // host → tripulantes vivos: corpo sinalizado
        Settings = 220,      // host → clientes com mod: valores da aba "Caça ao Fantasma"
    }

    internal static class GhostNet
    {
        public const byte First = (byte)GhostRpc.Handshake, Last = (byte)GhostRpc.Settings;

        // ---------- quem tem o mod ----------
        private static readonly Dictionary<int, string> _modded = new Dictionary<int, string>();
        public static bool HostHasMod;
        private static int _handshakeTries;
        private static float _nextHandshake;

        public static bool IsModded(int clientId)
        {
            var c = AmongUsClient.Instance;
            if (c == null) return false;
            return clientId == c.ClientId || _modded.ContainsKey(clientId);
        }

        public static bool IsModded(PlayerControl pc) => pc != null && IsModded(pc.OwnerId);

        public static void ResetSession()
        {
            _modded.Clear();
            HostHasMod = false;
            HostSettings = null;
            _handshakeTries = 0;
            _nextHandshake = 0f;
        }

        public static void OnClientLeft(int clientId) => _modded.Remove(clientId);

        /// Cliente: anuncia ao host que tem o mod (até 5 tentativas, a cada 2 s, até receber o Ack).
        public static void TickHandshake(float now)
        {
            var c = AmongUsClient.Instance;
            if (c == null || c.AmHost) { HostHasMod = c != null && c.AmHost; return; }
            if (HostHasMod || _handshakeTries >= 5 || now < _nextHandshake) return;
            if (PlayerControl.LocalPlayer == null || c.GameState == InnerNetClient.GameStates.NotJoined) return;
            _handshakeTries++;
            _nextHandshake = now + 2f;
            var w = Start(GhostRpc.Handshake, c.HostId);
            w.Write(CacaAoFantasmaPlugin.Version);
            Finish(w);
        }

        // ---------- valores da aba (host → clientes) ----------
        /// Valores recebidos do host (ordem de GhostSettings.All); null = ainda não recebeu.
        public static float[] HostSettings;

        /// Valor que a aba deve mostrar: no host, o da config; no cliente, o que o host enviou.
        public static float? ShownSetting(Core.GhostHunt.GhostSettingId id)
        {
            var c = AmongUsClient.Instance;
            if (c == null || c.AmHost || c.GameState == InnerNetClient.GameStates.NotJoined) return GhostConfig.Get(id);
            var v = HostSettings;
            return v != null && (int)id < v.Length ? v[(int)id] : (float?)null;
        }

        private static void WriteSettings(MessageWriter w)
        {
            var all = Core.GhostHunt.GhostSettings.All;
            w.Write((byte)all.Length);
            foreach (var d in all) w.Write(GhostConfig.Get(d.Id));
        }

        public static void SendSettingsTo(int clientId)
        {
            var w = Start(GhostRpc.Settings, clientId);
            WriteSettings(w);
            Finish(w);
        }

        /// Host: envia os valores atuais a todos os clientes com o mod (só por RPC direcionada).
        public static void BroadcastSettings()
        {
            var c = AmongUsClient.Instance;
            if (c == null || !c.AmHost || PlayerControl.LocalPlayer == null) return;
            foreach (var id in new List<int>(_modded.Keys)) SendSettingsTo(id);
        }

        // ---------- envio ----------
        public static MessageWriter Start(GhostRpc id, int targetClientId) =>
            AmongUsClient.Instance.StartRpcImmediately(PlayerControl.LocalPlayer.NetId, (byte)id, SendOption.Reliable, targetClientId);

        public static void Finish(MessageWriter w) => AmongUsClient.Instance.FinishRpcImmediately(w);

        /// <summary>
        /// Host: entrega algo a um jogador. Se for o próprio host, roda <paramref name="local"/>; se o jogador tiver o mod,
        /// manda a RPC; senão não envia nada e retorna false.
        /// </summary>
        public static bool SendTo(PlayerControl target, GhostRpc id, Action<MessageWriter> write, Action local)
        {
            if (target == null) return false;
            if (target.AmOwner) { local(); return true; }
            if (!IsModded(target)) return false;
            var w = Start(id, target.OwnerId);
            write(w);
            Finish(w);
            return true;
        }

        /// <summary>Envia chat normal do jogo só para um cliente (funciona com clientes sem o mod).</summary>
        public static void SendVanillaChatTo(int clientId, string text)
        {
            var w = AmongUsClient.Instance.StartRpcImmediately(PlayerControl.LocalPlayer.NetId, (byte)RpcCalls.SendChat, SendOption.Reliable, clientId);
            w.Write(text);
            AmongUsClient.Instance.FinishRpcImmediately(w);
        }

        // ---------- recepção ----------
        public static void Dispatch(PlayerControl sender, GhostRpc id, MessageReader r)
        {
            var c = AmongUsClient.Instance;
            bool fromHost = sender.OwnerId == c.HostId;
            switch (id)
            {
                case GhostRpc.Handshake:
                    if (!c.AmHost) return;
                    _modded[sender.OwnerId] = r.ReadString();
                    var ack = Start(GhostRpc.HandshakeAck, sender.OwnerId);
                    ack.Write(CacaAoFantasmaPlugin.Version);
                    Finish(ack);
                    SendSettingsTo(sender.OwnerId);
                    return;
                case GhostRpc.HandshakeAck:
                    if (fromHost) { HostHasMod = true; CacaAoFantasmaPlugin.Logger.LogInfo($"Host tem o mod (v{r.ReadString()})."); }
                    return;
                case GhostRpc.Request:
                    if (c.AmHost) GhostHost.HandleRequest(sender, r);
                    return;
            }
            // Daqui para baixo: só aceita mensagens vindas do host.
            if (!fromHost) { CacaAoFantasmaPlugin.Logger.LogWarning($"RPC {id} ignorada: não veio do host."); return; }
            switch (id)
            {
                case GhostRpc.Assign: GhostLocal.OnAssign(GhostLocal.AssignData.Read(r)); break;
                case GhostRpc.Result: GhostLocal.OnResult(r.ReadByte(), r.ReadByte(), r.ReadSingle(), r.ReadString()); break;
                case GhostRpc.Targets:
                {
                    int n = r.ReadByte();
                    var ids = new List<byte>(n);
                    for (int i = 0; i < n; i++) ids.Add(r.ReadByte());
                    GhostLocal.OnTargets(ids);
                    break;
                }
                case GhostRpc.SpiritMessage: GhostLocal.OnSpiritMessage(r.ReadString()); break;
                case GhostRpc.Flicker: GhostLocal.OnFlicker(r.ReadSingle()); break;
                case GhostRpc.Haunt: GhostLocal.OnHaunt(r.ReadSingle(), r.ReadSingle()); break;
                case GhostRpc.BodyMarked: GhostLocal.OnBodyMarked(r.ReadByte(), r.ReadByte()); break;
                case GhostRpc.Settings:
                {
                    int n = r.ReadByte();
                    var values = new float[n];
                    for (int i = 0; i < n; i++) values[i] = r.ReadSingle();
                    HostSettings = values;
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Intercepta só as RPCs do mod (210–219) ANTES do código do jogo, que não as conhece.
    /// Todas as outras seguem intactas para o jogo.
    /// </summary>
    [HarmonyPatch(typeof(PlayerControl), "HandleRpc")]
    internal static class HandleRpcPatch
    {
        public static bool Prefix(PlayerControl __instance, byte callId, MessageReader reader)
        {
            if (callId < GhostNet.First || callId > GhostNet.Last) return true;
            try { GhostNet.Dispatch(__instance, (GhostRpc)callId, reader); }
            catch (Exception e) { CacaAoFantasmaPlugin.Logger.LogError($"RPC {callId}: {e}"); }
            return false;
        }
    }
}
