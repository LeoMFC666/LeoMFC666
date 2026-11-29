using System;
using System.Collections.Generic;
using CacaAoFantasma.Core.GhostHunt;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CacaAoFantasma.GhostHunt
{
    /// <summary>
    /// Aba "Caça ao Fantasma" em Definições do Jogo → Definições das Funções, ao lado das abas das funções do jogo.
    /// Tudo é montado com os MODELOS do próprio menu (RolesSettingsMenu.roleSettingsTabButtonOrigin, numberOptionOrigin,
    /// checkboxOrigin), então tem a mesma aparência. Os botões − / + são do mod: gravam na config do anfitrião
    /// (GhostConfig) e nunca nas opções do jogo. Só o anfitrião edita; os outros (com o mod) veem os valores dele.
    /// </summary>
    internal static class GhostSettingsTab
    {
        private sealed class Row
        {
            public GhostSettingDef Def;
            public GameObject Root;
            public TextMeshPro Value;
            public SpriteRenderer Check;
            public PassiveButton Plus, Minus, Toggle;
        }

        private static RolesSettingsMenu _menu;
        private static RoleSettingsTabButton _tab;
        private static GameObject _content;
        private static readonly List<Row> Rows = new List<Row>();
        private static bool _open;
        private static float _rowStep = 0.45f;

        private static bool IsHost => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost;

        // ---------- botão da aba ----------

        public static void EnsureTab(RolesSettingsMenu menu)
        {
            if (menu == null || menu.roleSettingsTabButtonOrigin == null || menu.roleSettingsTabParent == null) return;
            if (_menu != null && _menu.Pointer == menu.Pointer && _tab != null) return;
            _menu = menu; _tab = null; _content = null; Rows.Clear(); _open = false;

            // Abas existentes (as do jogo), da esquerda para a direita.
            var xs = new List<float>();
            Transform last = null;
            foreach (var t in menu.roleSettingsTabParent.GetComponentsInChildren<RoleSettingsTabButton>(true))
            {
                if (t.transform.parent != menu.roleSettingsTabParent) continue;
                xs.Add(t.transform.localPosition.x);
                if (last == null || t.transform.localPosition.x > last.localPosition.x) last = t.transform;
            }
            if (last == null) return; // o jogo ainda não criou as abas: tenta de novo no próximo OpenMenu
            xs.Sort();
            float step = xs.Count >= 2 ? xs[1] - xs[0] : 1f;

            var tab = UnityEngine.Object.Instantiate(menu.roleSettingsTabButtonOrigin, menu.roleSettingsTabParent);
            tab.name = "CacaAoFantasmaTab";
            tab.transform.localPosition = last.localPosition + new Vector3(step, 0f, 0f);
            tab.transform.localScale = last.localScale;
            var icon = Sprites.Get("assombrar");
            if (tab.icon != null && icon != null) tab.icon.sprite = icon;
            if (tab.background != null) tab.background.color = new Color(0.55f, 0.35f, 0.95f, 1f);
            var btn = tab.button ?? tab.GetComponent<PassiveButton>();
            if (btn == null) { UnityEngine.Object.Destroy(tab.gameObject); return; }
            btn.OnClick = new Button.ButtonClickedEvent();
            btn.OnClick.AddListener((UnityAction)(Action)(() => Safe(Open)));
            tab.gameObject.SetActive(true);
            _tab = tab;

            // A fileira de abas rola na horizontal: amplia o limite para a aba nova ficar alcançável.
            var scroller = menu.roleTabsScroller;
            if (scroller != null && scroller.ContentXBounds != null)
            {
                var b = scroller.ContentXBounds;
                if (Math.Abs(b.min) >= Math.Abs(b.max)) b.min -= Math.Abs(step); else b.max += Math.Abs(step);
            }
        }

        // ---------- conteúdo ----------

        private static void Open()
        {
            var menu = _menu;
            if (menu == null) return;
            if (menu.currentTabButton != null) menu.currentTabButton.SelectButton(false);
            if (menu.AllButton != null) menu.AllButton.SelectButton(false);
            if (_tab != null && _tab.button != null) _tab.button.SelectButton(true);

            if (menu.RoleChancesSettings != null) menu.RoleChancesSettings.SetActive(false);
            if (menu.AdvancedRolesSettings != null) menu.AdvancedRolesSettings.SetActive(true);
            if (menu.advancedSettingChildren != null)
                foreach (var c in menu.advancedSettingChildren) if (c != null) c.gameObject.SetActive(false);

            if (menu.roleHeaderText != null) menu.roleHeaderText.text = "Caça ao Fantasma";
            if (menu.roleHeaderSprite != null) menu.roleHeaderSprite.color = new Color(0.55f, 0.35f, 0.95f, 1f);
            if (menu.roleDescriptionText != null)
                menu.roleDescriptionText.text = "Tripulante que, ao morrer, ajuda os vivos: fala com um tripulante, pisca a luz dos impostores, " +
                                                "sabota, fecha portas, sinaliza corpos e assombra. Criado por ZAPZYN.";
            if (menu.roleScreenshot != null) { var s = Sprites.Get("falar"); if (s != null) menu.roleScreenshot.sprite = s; }

            BuildRows(menu);
            if (_content != null) _content.SetActive(true);
            _open = true;
            Refresh();
            if (menu.scrollBar != null)
            {
                menu.scrollBar.SetYBoundsMax(Math.Max(0f, (Rows.Count - 3) * _rowStep));
                menu.scrollBar.ScrollToTop();
            }
        }

        public static void Hide()
        {
            _open = false;
            if (_content != null) _content.SetActive(false);
            if (_tab != null && _tab.button != null) _tab.button.SelectButton(false);
        }

        private static void BuildRows(RolesSettingsMenu menu)
        {
            if (_content != null) return;
            var parent = menu.AdvancedRolesSettings != null ? menu.AdvancedRolesSettings.transform : menu.transform;
            _content = new GameObject("CacaAoFantasmaOptions");
            _content.transform.SetParent(parent, false);
            _content.layer = parent.gameObject.layer;

            _rowStep = Math.Abs(RolesSettingsMenu.Y_ADVANCED_OFFSET) > 0.01f ? Math.Abs(RolesSettingsMenu.Y_ADVANCED_OFFSET) : 0.45f;
            float x = RolesSettingsMenu.X_ADVANCED_START, y = RolesSettingsMenu.Y_ADVANCED_START;
            int mask = RolesSettingsMenu.MASK_LAYER;

            foreach (var def in GhostSettings.All)
            {
                var row = def.Kind == SettingKind.Toggle ? MakeToggle(menu, def, mask) : MakeNumber(menu, def, mask);
                if (row == null) continue;
                row.Root.transform.localPosition = new Vector3(x, y, -2f);
                y -= _rowStep;
                Rows.Add(row);
            }
        }

        private static void StripTranslators(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<TextTranslatorTMP>(true)) UnityEngine.Object.Destroy(t);
        }

        /// Mesma máscara/stencil que o jogo aplica às opções (para o texto não vazar fora do painel ao rolar).
        private static void ApplyMask(GameObject go, int mask)
        {
            foreach (var r in go.GetComponentsInChildren<SpriteRenderer>(true)) r.material.SetInt(PlayerMaterial.MaskLayer, mask);
            foreach (var t in go.GetComponentsInChildren<TextMeshPro>(true))
            {
                t.fontMaterial.SetFloat("_StencilComp", 3f);
                t.fontMaterial.SetFloat("_Stencil", mask);
            }
        }

        private static void Wire(PassiveButton b, Action a)
        {
            if (b == null) return;
            b.OnClick = new Button.ButtonClickedEvent();
            b.OnClick.AddListener((UnityAction)(Action)(() => Safe(a)));
        }

        private static Row MakeNumber(RolesSettingsMenu menu, GhostSettingDef def, int mask)
        {
            if (menu.numberOptionOrigin == null) return null;
            var opt = UnityEngine.Object.Instantiate(menu.numberOptionOrigin, _content.transform);
            opt.name = "CacaAoFantasma_" + def.Id;
            opt.SetClickMask(menu.ButtonClickMask);
            var row = new Row { Def = def, Root = opt.gameObject, Value = opt.ValueText, Plus = opt.PlusBtn, Minus = opt.MinusBtn };
            StripTranslators(opt.gameObject);
            if (opt.TitleText != null) opt.TitleText.text = def.Label;
            UnityEngine.Object.Destroy(opt); // tira só a lógica do jogo (que gravaria nas opções da partida); o visual fica
            ApplyMask(row.Root, mask);
            Wire(row.Plus, () => Change(def, +1));
            Wire(row.Minus, () => Change(def, -1));
            row.Root.SetActive(true);
            return row;
        }

        private static Row MakeToggle(RolesSettingsMenu menu, GhostSettingDef def, int mask)
        {
            if (menu.checkboxOrigin == null) return null;
            var opt = UnityEngine.Object.Instantiate(menu.checkboxOrigin, _content.transform);
            opt.name = "CacaAoFantasma_" + def.Id;
            opt.SetClickMask(menu.ButtonClickMask);
            var row = new Row { Def = def, Root = opt.gameObject, Check = opt.CheckMark, Toggle = opt.GetComponentInChildren<PassiveButton>(true) };
            StripTranslators(opt.gameObject);
            if (opt.TitleText != null) opt.TitleText.text = def.Label;
            UnityEngine.Object.Destroy(opt);
            ApplyMask(row.Root, mask);
            Wire(row.Toggle, () => Change(def, +1));
            row.Root.SetActive(true);
            return row;
        }

        private static void Change(GhostSettingDef def, int dir)
        {
            if (!IsHost) return; // só o anfitrião muda; o host revalida tudo ao sortear e ao usar habilidades
            float now = GhostConfig.Get(def.Id);
            float next = def.Next(now, dir);
            if (Math.Abs(next - now) < 0.001f) return;
            GhostConfig.Set(def.Id, next);
            GhostNet.BroadcastSettings();
            Refresh();
        }

        /// Atualiza textos e botões (chamado a cada frame com a aba aberta: clientes recebem valores do host a qualquer hora).
        public static void Refresh()
        {
            if (!_open) return;
            bool host = IsHost;
            foreach (var r in Rows)
            {
                if (r.Root == null) continue;
                float? v = GhostNet.ShownSetting(r.Def.Id);
                if (r.Value != null) r.Value.text = v.HasValue ? r.Def.Format(v.Value) : "?";
                if (r.Check != null) r.Check.enabled = v.HasValue && v.Value >= 0.5f;
                if (r.Plus != null) r.Plus.gameObject.SetActive(host && v.HasValue && r.Def.CanIncrease(v.Value));
                if (r.Minus != null) r.Minus.gameObject.SetActive(host && v.HasValue && r.Def.CanDecrease(v.Value));
                if (r.Toggle != null) r.Toggle.enabled = host;
            }
        }

        private static void Safe(Action a)
        {
            try { a(); } catch (Exception e) { CacaAoFantasmaPlugin.Logger.LogError($"Aba Caça ao Fantasma: {e}"); }
        }

        public static void OnMenuGone()
        {
            _menu = null; _tab = null; _content = null; Rows.Clear(); _open = false;
        }
    }

    // ---------- ganchos no menu de funções do jogo ----------

    [HarmonyPatch(typeof(RolesSettingsMenu), "OpenMenu")]
    internal static class RolesMenuOpenPatch
    {
        public static void Postfix(RolesSettingsMenu __instance)
        {
            try { GhostSettingsTab.Hide(); GhostSettingsTab.EnsureTab(__instance); }
            catch (Exception e) { CacaAoFantasmaPlugin.Logger.LogError($"Aba Caça ao Fantasma (abrir): {e}"); }
        }
    }

    [HarmonyPatch(typeof(RolesSettingsMenu), "ChangeTab")]
    internal static class RolesMenuChangeTabPatch
    {
        public static void Prefix() => GhostSettingsTab.Hide();
    }

    [HarmonyPatch(typeof(RolesSettingsMenu), "OpenChancesTab")]
    internal static class RolesMenuChancesTabPatch
    {
        public static void Prefix() => GhostSettingsTab.Hide();
    }

    [HarmonyPatch(typeof(RolesSettingsMenu), "CloseMenu")]
    internal static class RolesMenuClosePatch
    {
        public static void Postfix() => GhostSettingsTab.Hide();
    }

    [HarmonyPatch(typeof(RolesSettingsMenu), "Update")]
    internal static class RolesMenuUpdatePatch
    {
        public static void Postfix() => GhostSettingsTab.Refresh();
    }
}
