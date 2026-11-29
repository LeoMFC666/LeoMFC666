using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using CacaAoFantasma.Core.GhostHunt;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CacaAoFantasma.GhostHunt
{
    /// <summary>
    /// Ícones dos botões. Padrão: PNGs embutidos na DLL (FALAR e PISCAR LUZ = imagens fornecidas pelo ZAPZYN).
    /// Para trocar sem recompilar: coloque &lt;nome&gt;.png em BepInEx/config/CacaAoFantasma/
    /// (falar, piscar_luz, sabotar, portas, sinalizar, assombrar).
    /// </summary>
    internal static class Sprites
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string name)
        {
            if (Cache.TryGetValue(name, out var s) && s != null) return s;
            try
            {
                byte[] bytes = null;
                string file = Path.Combine(BepInEx.Paths.ConfigPath, "CacaAoFantasma", name + ".png");
                if (File.Exists(file)) bytes = File.ReadAllBytes(file);
                else
                {
                    using var st = typeof(Sprites).Assembly.GetManifestResourceStream("CacaAoFantasma.Resources." + name + ".png");
                    if (st == null) return null;
                    using var ms = new MemoryStream();
                    st.CopyTo(ms);
                    bytes = ms.ToArray();
                }
                var tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                if (!ImageConversion.LoadImage(tex, (Il2CppStructArray<byte>)bytes, false)) return null;
                tex.hideFlags |= HideFlags.HideAndDontSave;
                s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width / 1.1f);
                s.hideFlags |= HideFlags.HideAndDontSave;
                Cache[name] = s;
                return s;
            }
            catch (Exception e) { CacaAoFantasmaPlugin.Logger.LogError($"Ícone {name}: {e.Message}"); return null; }
        }
    }

    /// <summary>
    /// Botões no HUD, clonados do botão de matar do próprio jogo (ActionButton): mesmo tamanho, posição na grade do
    /// canto inferior direito, contador de recarga e estado ativado/desativado nativos.
    /// </summary>
    internal static class GhostButtons
    {
        private sealed class Btn
        {
            public ActionButton Button;
            public GhostAbility Ability;
            public Func<bool> Visible;
        }

        private static readonly List<Btn> Buttons = new List<Btn>();
        private static readonly List<Btn> SabotageButtons = new List<Btn>();
        private static HudManager _owner;
        private static bool _sabotageMenuOpen;

        private static ActionButton Create(HudManager hud, string label, string icon, Action onClick)
        {
            var template = hud.KillButton;
            var b = UnityEngine.Object.Instantiate(template, template.transform.parent);
            b.name = "CacaAoFantasma_" + label;
            foreach (var tt in b.GetComponentsInChildren<TextTranslatorTMP>(true)) UnityEngine.Object.Destroy(tt);
            var pb = b.GetComponent<PassiveButton>();
            pb.OnClick = new Button.ButtonClickedEvent();
            pb.OnClick.AddListener((UnityAction)(Action)(() => { try { onClick(); } catch (Exception e) { CacaAoFantasmaPlugin.Logger.LogError(e); } }));
            var sprite = Sprites.Get(icon);
            if (sprite != null) b.graphic.sprite = sprite;
            b.OverrideText(label);
            b.gameObject.SetActive(false);
            return b;
        }

        private static void EnsureCreated(HudManager hud)
        {
            if (_owner == hud && Buttons.Count > 0 && Buttons[0].Button != null) return;
            Buttons.Clear(); SabotageButtons.Clear(); _owner = hud; _sabotageMenuOpen = false;
            if (hud.KillButton == null) return;

            // FALAR e PISCAR LUZ: a imagem já traz o nome, então o rótulo de baixo fica vazio.
            Add(hud, "", "falar", GhostAbility.Speak, () => !GhostLocal.MessageUsed, OnSpeak);
            Add(hud, "", "piscar_luz", GhostAbility.Flicker, () => true, () => GhostLocal.Request(GhostAbility.Flicker));
            Add(hud, "SABOTAR", "sabotar", GhostAbility.Sabotage, () => GhostLocal.Settings != null && GhostLocal.Settings.AllowSabotage, ToggleSabotageMenu);
            Add(hud, "PORTAS", "portas", GhostAbility.Doors, () => true, () => GhostLocal.Request(GhostAbility.Doors));
            Add(hud, "SINALIZAR", "sinalizar", GhostAbility.MarkBody, () => true, () => GhostLocal.Request(GhostAbility.MarkBody));
            Add(hud, "ASSOMBRAR", "assombrar", GhostAbility.Haunt, () => true, () => GhostLocal.Request(GhostAbility.Haunt));
        }

        private static void Add(HudManager hud, string label, string icon, GhostAbility a, Func<bool> visible, Action click)
        {
            Buttons.Add(new Btn { Button = Create(hud, label, icon, () => { if (Usable(a)) click(); }), Ability = a, Visible = visible });
        }

        private static bool Usable(GhostAbility a) => GhostLocal.Active && !GhostLocal.IsPending(a) && GhostLocal.Remaining(a) <= 0f;

        private static void OnSpeak()
        {
            if (GhostLocal.MessageUsed) { GhostLocal.Notify(GhostRejectText.Of(GhostReject.AlreadyUsed)); return; }
            GhostLocal.Request(GhostAbility.Speak, stage: 0);
        }

        /// SABOTAR abre uma fileira com as sabotagens que ESTE mapa suporta (mesmo estilo de botão).
        private static void ToggleSabotageMenu()
        {
            _sabotageMenuOpen = !_sabotageMenuOpen;
            foreach (var s in SabotageButtons) if (s.Button != null) UnityEngine.Object.Destroy(s.Button.gameObject);
            SabotageButtons.Clear();
            if (!_sabotageMenuOpen) return;

            var hud = HudManager.Instance;
            var anchor = Buttons.Find(b => b.Ability == GhostAbility.Sabotage)?.Button;
            var options = SabotageRules.Available(GhostHost.MapHasActivatable);
            if (options.Count == 0) { GhostLocal.Notify(GhostRejectText.Of(GhostReject.SabotageUnavailable)); _sabotageMenuOpen = false; return; }
            for (int i = 0; i < options.Count; i++)
            {
                byte sys = options[i].SystemId;
                var b = Create(hud, options[i].Label, "sabotar", () =>
                {
                    _sabotageMenuOpen = true; ToggleSabotageMenu(); // fecha o menu
                    if (Usable(GhostAbility.Sabotage)) GhostLocal.Request(GhostAbility.Sabotage, system: sys);
                });
                // Fora da grade: fileira horizontal acima do botão SABOTAR.
                b.transform.SetParent(hud.transform, true);
                if (anchor != null)
                    b.transform.position = anchor.transform.position + new Vector3(-(options.Count - 1 - i) * 0.9f, 1.0f, 0f);
                b.transform.localScale = anchor != null ? anchor.transform.lossyScale * 0.8f : Vector3.one * 0.8f;
                b.gameObject.SetActive(true);
                SabotageButtons.Add(new Btn { Button = b, Ability = GhostAbility.Sabotage, Visible = () => true });
            }
        }

        public static void Tick(HudManager hud)
        {
            bool show = GhostLocal.Active && hud.KillButton != null;
            if (!show && Buttons.Count == 0) return;
            EnsureCreated(hud);
            foreach (var b in Buttons)
            {
                if (b.Button == null) continue;
                bool visible = show && b.Visible();
                if (b.Button.gameObject.activeSelf != visible) b.Button.gameObject.SetActive(visible);
                if (!visible) continue;
                float max = GhostLocal.Settings != null ? GhostLocal.Settings.MaxOf(b.Ability) : 1f;
                float rem = GhostLocal.Remaining(b.Ability);
                b.Button.SetCoolDown(rem, Math.Max(max, 0.01f));
                if (Usable(b.Ability)) b.Button.SetEnabled(); else b.Button.SetDisabled();
            }
            if (!show && _sabotageMenuOpen) { _sabotageMenuOpen = true; ToggleSabotageMenu(); }
        }
    }

    /// <summary>
    /// Janela de seleção de jogador: o menu do Metamorfo do próprio jogo (ShapeshifterMinigame), o mesmo tipo de
    /// janela que mods como o EHR usam para escolher alvo. Os painéis são refeitos só com os ids que o HOST enviou
    /// (tripulantes vivos; impostores nunca aparecem) e o clique chama o FALAR em vez de metamorfosear.
    /// </summary>
    internal static class PlayerPicker
    {
        private static ShapeshifterMinigame _menu;
        private static List<byte> _ids;
        private static Action<byte> _onPick;

        public static void Open(List<byte> ids, Action<byte> onPick)
        {
            try
            {
                var role = RoleManager.Instance.GetRole(AmongUs.GameOptions.RoleTypes.Shapeshifter);
                var ss = role != null ? role.TryCast<ShapeshifterRole>() : null;
                if (ss == null || ss.ShapeshifterMenu == null) { GhostLocal.Notify("Janela de seleção indisponível nesta versão do jogo."); return; }
                _ids = ids; _onPick = onPick;
                _menu = UnityEngine.Object.Instantiate(ss.ShapeshifterMenu);
                _menu.transform.SetParent(Camera.main.transform, false);
                _menu.transform.localPosition = new Vector3(0f, 0f, -50f);
                _menu.Begin(null);
            }
            catch (Exception e)
            {
                _menu = null;
                CacaAoFantasmaPlugin.Logger.LogError($"Seleção de jogador: {e}");
                GhostLocal.Notify("Não foi possível abrir a seleção de jogador.");
            }
        }

        public static bool Owns(ShapeshifterMinigame m) => _menu != null && m != null && m.Pointer == _menu.Pointer;

        public static void Populate(ShapeshifterMinigame m)
        {
            foreach (var p in m.potentialVictims) if (p != null) UnityEngine.Object.Destroy(p.gameObject);
            m.potentialVictims.Clear();
            int i = 0;
            foreach (var id in _ids)
            {
                var info = GameData.Instance.GetPlayerById(id);
                if (info == null || info.IsDead || info.Disconnected) continue;
                var panel = UnityEngine.Object.Instantiate(m.PanelPrefab, m.transform);
                int col = i % 3, row = i / 3;
                panel.transform.localPosition = new Vector3(m.XStart + col * m.XOffset, m.YStart + row * m.YOffset, -1f);
                byte pick = id;
                panel.SetPlayer(i, info, (Action)(() => Pick(m, pick)));
                m.potentialVictims.Add(panel);
                i++;
            }
        }

        private static void Pick(ShapeshifterMinigame m, byte id)
        {
            var cb = _onPick;
            _menu = null; _onPick = null;
            try { m.Close(); } catch (Exception) { }
            cb?.Invoke(id);
        }
    }

    [HarmonyPatch(typeof(ShapeshifterMinigame), "Begin")]
    internal static class PickerBeginPatch
    {
        public static void Postfix(ShapeshifterMinigame __instance)
        {
            if (PlayerPicker.Owns(__instance)) PlayerPicker.Populate(__instance);
        }
    }

    /// <summary>
    /// Caixa de texto do FALAR: usa o campo de chat do próprio jogo. Depois de escolher o destinatário, a PRÓXIMA
    /// mensagem enviada no chat não vai para o chat: vira a mensagem espiritual, enviada ao host para validação.
    /// </summary>
    internal static class SpiritChat
    {
        private static byte? _recipient;

        public static bool Composing => _recipient.HasValue;

        public static void Begin(byte recipient)
        {
            if (!GhostLocal.Active || GhostLocal.MessageUsed) return;
            _recipient = recipient;
            var info = GameData.Instance.GetPlayerById(recipient);
            var chat = HudManager.Instance != null ? HudManager.Instance.Chat : null;
            if (chat == null) { _recipient = null; return; }
            chat.SetVisible(true);
            if (!chat.IsOpenOrOpening) chat.Toggle();
            chat.AddChatWarning($"MENSAGEM ESPIRITUAL para {info?.PlayerName}: escreva e envie. 1 envio por partida. " +
                                "Citar 2 ou mais impostores troca os nomes por * e BLOQUEIA suas habilidades.");
        }

        public static void Cancel() => _recipient = null;

        /// true = a mensagem foi consumida pelo FALAR (não vai para o chat).
        public static bool TryConsume(ChatController chat)
        {
            if (!_recipient.HasValue) return false;
            string text = chat.freeChatField != null ? chat.freeChatField.Text : null;
            if (string.IsNullOrWhiteSpace(text)) return true; // vazio: ignora, continua compondo
            if (text.Length > SpiritMessage.MaxLength) { chat.AddChatWarning($"Máximo de {SpiritMessage.MaxLength} caracteres."); return true; }
            byte to = _recipient.Value;
            _recipient = null;
            chat.freeChatField.Clear();
            GhostLocal.Request(GhostAbility.Speak, stage: 1, recipient: to, text: text);
            return true;
        }
    }

    [HarmonyPatch(typeof(ChatController), "SendChat")]
    internal static class SpiritChatSendPatch
    {
        public static bool Prefix(ChatController __instance) => !SpiritChat.TryConsume(__instance);
    }
}
