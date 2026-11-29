using System.Collections.Generic;
using BepInEx.Configuration;
using CacaAoFantasma.Core.GhostHunt;

namespace CacaAoFantasma.GhostHunt
{
    /// <summary>
    /// Configurações do Caça ao Fantasma (arquivo do BepInEx: dev.zapzyn.cacaaofantasma.cfg).
    /// As opções da aba "Caça ao Fantasma" (GhostSettings.All) são editadas no jogo pelo ANFITRIÃO, na sala de espera,
    /// e ficam salvas neste arquivo. Os limites (até 15 fantasmas, até 35 s) vêm de GhostSettings.
    /// </summary>
    internal static class GhostConfig
    {
        public static ConfigEntry<bool> Enabled;
        public static ConfigEntry<float> HauntSpeedMultiplier;
        public static ConfigEntry<bool> WelcomeEnabled;
        public static ConfigEntry<bool> CreatorBadge;
        public static ConfigEntry<string> CreatorFriendCode;

        private static readonly Dictionary<GhostSettingId, ConfigEntry<float>> Entries = new Dictionary<GhostSettingId, ConfigEntry<float>>();

        public sealed class FloatSetting { private readonly GhostSettingId _id; public FloatSetting(GhostSettingId id) { _id = id; } public float Value => Get(_id); }
        public sealed class IntSetting { private readonly GhostSettingId _id; public IntSetting(GhostSettingId id) { _id = id; } public int Value => (int)System.Math.Round(Get(_id)); }
        public sealed class BoolSetting { private readonly GhostSettingId _id; public BoolSetting(GhostSettingId id) { _id = id; } public bool Value => Get(_id) >= 0.5f; }

        public static readonly IntSetting Count = new IntSetting(GhostSettingId.Count);
        public static readonly IntSetting Chance = new IntSetting(GhostSettingId.Chance);
        public static readonly FloatSetting FlickerCooldown = new FloatSetting(GhostSettingId.FlickerCooldown);
        public static readonly FloatSetting FlickerDuration = new FloatSetting(GhostSettingId.FlickerDuration);
        public static readonly FloatSetting SabotageCooldown = new FloatSetting(GhostSettingId.SabotageCooldown);
        public static readonly FloatSetting DoorsCooldown = new FloatSetting(GhostSettingId.DoorsCooldown);
        public static readonly FloatSetting MarkBodyCooldown = new FloatSetting(GhostSettingId.MarkBodyCooldown);
        public static readonly FloatSetting HauntCooldown = new FloatSetting(GhostSettingId.HauntCooldown);
        public static readonly FloatSetting HauntDuration = new FloatSetting(GhostSettingId.HauntDuration);
        public static readonly BoolSetting AllowSabotage = new BoolSetting(GhostSettingId.AllowSabotage);

        private static readonly Dictionary<GhostSettingId, string> Keys = new Dictionary<GhostSettingId, string>
        {
            { GhostSettingId.Count, "Quantidade" }, { GhostSettingId.Chance, "ChanceDaFuncao" },
            { GhostSettingId.FlickerCooldown, "RecargaPiscarLuz" }, { GhostSettingId.FlickerDuration, "DuracaoPiscarLuz" },
            { GhostSettingId.SabotageCooldown, "RecargaSabotar" }, { GhostSettingId.DoorsCooldown, "RecargaPortas" },
            { GhostSettingId.MarkBodyCooldown, "RecargaSinalizar" }, { GhostSettingId.HauntCooldown, "RecargaAssombrar" },
            { GhostSettingId.HauntDuration, "DuracaoAssombrar" }, { GhostSettingId.AllowSabotage, "PermitirSabotar" },
        };

        public static float Get(GhostSettingId id)
        {
            var def = GhostSettings.Def(id);
            return Entries.TryGetValue(id, out var e) ? def.Clamp(e.Value) : def.Default;
        }

        public static void Set(GhostSettingId id, float value)
        {
            if (Entries.TryGetValue(id, out var e)) e.Value = GhostSettings.Def(id).Clamp(value); // o BepInEx salva no arquivo
        }

        public static void Bind(ConfigFile cfg)
        {
            const string g = "CacaAoFantasma";
            Enabled = cfg.Bind(g, "Ativado", true, "Liga/desliga a função Caça ao Fantasma (decisão do anfitrião).");
            foreach (var def in GhostSettings.All)
            {
                string desc = def.Kind == SettingKind.Toggle
                    ? $"{def.Label}: 1 = sim, 0 = não. Também editável no jogo (Definições das Funções → Caça ao Fantasma)."
                    : $"{def.Label}: de {def.Min} a {def.Max}, passo {def.Step}. Também editável no jogo (Definições das Funções → Caça ao Fantasma).";
                Entries[def.Id] = cfg.Bind(g, Keys[def.Id], def.Default,
                    new ConfigDescription(desc, new AcceptableValueRange<float>(def.Min, def.Max)));
            }
            HauntSpeedMultiplier = cfg.Bind(g, "VelocidadeAssombrado", 0.5f,
                new ConfigDescription("Multiplicador de velocidade do impostor assombrado.", new AcceptableValueRange<float>(0.2f, 1f)));
            WelcomeEnabled = cfg.Bind("BoasVindas", "Ativado", true, "Mostra a mensagem de boas-vindas ao criar/entrar numa sala.");
            CreatorBadge = cfg.Bind("Criador", "MostrarEtiqueta", true, "Mostra a etiqueta CRIADOR DO MOD sob o nome do ZAPZYN.");
            CreatorFriendCode = cfg.Bind("Criador", "FriendCodeDoCriador", "",
                "Friend code do ZAPZYN (ex.: nome#1234). Vazio = reconhece pelo nome 'ZAPZYN' (qualquer um pode usar esse nome).");
        }
    }
}
