using System;
using HarmonyLib;
using InnerNet;
using CacaAoFantasma.Core.GhostHunt;
using UnityEngine;

namespace CacaAoFantasma.GhostHunt
{
    /// <summary>Boas-vindas e etiqueta do criador.</summary>
    internal static class Social
    {
        public static readonly WelcomeTracker Welcome = new WelcomeTracker();

        public static void Tick(HudManager hud, float now)
        {
            var c = AmongUsClient.Instance;
            if (c == null || c.GameState == InnerNetClient.GameStates.NotJoined || c.GameId == 0) { Welcome.LeaveRoom(); return; }
            Welcome.EnterRoom(c.GameId.ToString());
            if (!GhostConfig.WelcomeEnabled.Value) return;

            // Local: host ao criar a sala, ou qualquer jogador com o mod ao entrar (uma vez por sala).
            if (LobbyBehaviour.Instance != null && PlayerControl.LocalPlayer != null && hud.Chat != null && Welcome.TryShowLocal())
                hud.Chat.AddChatWarning(WelcomeTracker.Text);

            // Host: quem entrou SEM o mod recebe a frase pelo chat do jogo, só para ele.
            if (c.AmHost && LobbyBehaviour.Instance != null && PlayerControl.LocalPlayer != null)
            {
                foreach (var id in Welcome.DueGreetings(now, 3.0, GhostNet.IsModded, IsReady))
                {
                    try { GhostNet.SendVanillaChatTo(id, WelcomeTracker.Text); }
                    catch (Exception e) { CacaAoFantasmaPlugin.Logger.LogError($"Boas-vindas para {id}: {e.Message}"); }
                }
            }
        }

        private static bool IsReady(int clientId)
        {
            var cd = AmongUsClient.Instance.GetClient(clientId);
            return cd != null && cd.Character != null;
        }

        public static void TickCreator()
        {
            if (!GhostConfig.CreatorBadge.Value) return;
            string fc = GhostConfig.CreatorFriendCode.Value;
            foreach (var pc in PlayerControl.AllPlayerControls)
            {
                if (pc == null || pc.Data == null || pc.cosmetics == null || pc.cosmetics.nameText == null) continue;
                if (!CreatorIdentity.IsCreator(pc.Data.PlayerName, pc.Data.FriendCode, fc)) continue;
                var t = pc.cosmetics.nameText;
                string wanted = CreatorIdentity.WithTag(t.text);
                if (t.text != wanted) t.text = wanted; // só o texto do nome; roupa/cor/acessórios intocados
            }
        }
    }

    /// Laço principal (todo frame, em todos os clientes com o mod).
    [HarmonyPatch(typeof(HudManager), "Update")]
    internal static class HudUpdatePatch
    {
        public static void Postfix(HudManager __instance)
        {
            try
            {
                float now = Time.time;
                GhostNet.TickHandshake(now);
                GhostHost.Tick(now);
                GhostLocal.Tick(now);
                GhostButtons.Tick(__instance);
                Social.Tick(__instance, now);
                Social.TickCreator();
            }
            catch (Exception e) { CacaAoFantasmaPlugin.Logger.LogError($"Caça ao Fantasma (Update): {e}"); }
        }
    }

    [HarmonyPatch(typeof(AmongUsClient), "OnGameJoined")]
    internal static class GameJoinedPatch
    {
        public static void Postfix() { GhostNet.ResetSession(); GhostLocal.Reset(); }
    }

    [HarmonyPatch(typeof(AmongUsClient), "OnPlayerJoined")]
    internal static class PlayerJoinedPatch
    {
        public static void Postfix(ClientData data)
        {
            if (data == null || AmongUsClient.Instance == null || !AmongUsClient.Instance.AmHost) return;
            if (data.Id == AmongUsClient.Instance.ClientId) return;
            Social.Welcome.OnPlayerJoined(data.Id, Time.time);
        }
    }

    [HarmonyPatch(typeof(AmongUsClient), "OnPlayerLeft")]
    internal static class PlayerLeftPatch
    {
        public static void Postfix(ClientData data)
        {
            if (data == null) return;
            GhostNet.OnClientLeft(data.Id);
            Social.Welcome.OnPlayerLeft(data.Id);
        }
    }

    /// Evita boas-vindas duplicada: se a mesma frase chegar pelo chat depois de já ter sido mostrada, é descartada.
    [HarmonyPatch(typeof(ChatController), "AddChat")]
    internal static class WelcomeDedupePatch
    {
        public static bool Prefix(string chatText) => !Social.Welcome.IsDuplicateIncoming(chatText);
    }
}
