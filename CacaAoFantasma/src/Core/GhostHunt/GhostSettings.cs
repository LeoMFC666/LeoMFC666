using System;
using System.Globalization;

namespace CacaAoFantasma.Core.GhostHunt
{
    public enum GhostSettingId : byte
    {
        Count = 0, Chance = 1,
        FlickerCooldown = 2, FlickerDuration = 3,
        SabotageCooldown = 4, DoorsCooldown = 5, MarkBodyCooldown = 6,
        HauntCooldown = 7, HauntDuration = 8,
        AllowSabotage = 9,
    }

    public enum SettingKind : byte { Number, Percent, Seconds, Toggle }

    /// <summary>Uma linha da aba "Caça ao Fantasma" nas Definições das Funções.</summary>
    public sealed class GhostSettingDef
    {
        public readonly GhostSettingId Id;
        public readonly string Label;
        public readonly SettingKind Kind;
        public readonly float Min, Max, Step, Default;

        public GhostSettingDef(GhostSettingId id, string label, SettingKind kind, float min, float max, float step, float def)
        { Id = id; Label = label; Kind = kind; Min = min; Max = max; Step = step; Default = def; }

        /// <summary>Limita ao intervalo e encaixa no passo (como os botões − / + do jogo).</summary>
        public float Clamp(float v)
        {
            if (Kind == SettingKind.Toggle) return v >= 0.5f ? 1f : 0f;
            if (float.IsNaN(v)) v = Default;
            v = Math.Max(Min, Math.Min(Max, v));
            float steps = (float)Math.Round((v - Min) / Step);
            return Math.Max(Min, Math.Min(Max, Min + steps * Step));
        }

        /// <summary>Valor após apertar + (dir = 1) ou − (dir = −1). Toggle inverte.</summary>
        public float Next(float current, int dir)
        {
            if (Kind == SettingKind.Toggle) return current >= 0.5f ? 0f : 1f;
            return Clamp(Clamp(current) + Math.Sign(dir) * Step);
        }

        public bool CanIncrease(float v) => Kind == SettingKind.Toggle || Clamp(v) < Max;
        public bool CanDecrease(float v) => Kind == SettingKind.Toggle || Clamp(v) > Min;

        public string Format(float v)
        {
            v = Clamp(v);
            switch (Kind)
            {
                case SettingKind.Percent: return ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture) + "%";
                case SettingKind.Seconds: return v.ToString("0.#", CultureInfo.InvariantCulture) + "s";
                case SettingKind.Toggle: return v >= 0.5f ? "Sim" : "Não";
                default: return ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture);
            }
        }
    }

    /// <summary>
    /// Todas as opções da aba, com os limites pedidos: até 15 fantasmas por partida e no máximo 35 s em cada tempo.
    /// Passo de 2,5 s, igual às recargas das funções do jogo. Lógica pura: sem dependência do Unity/Among Us.
    /// </summary>
    public static class GhostSettings
    {
        public const int MaxGhosts = 15;
        public const float MaxSeconds = 35f;

        public static readonly GhostSettingDef[] All =
        {
            new GhostSettingDef(GhostSettingId.Count, "Quantidade de Fantasmas", SettingKind.Number, 0, MaxGhosts, 1, 1),
            new GhostSettingDef(GhostSettingId.Chance, "Chance", SettingKind.Percent, 0, 100, 10, 100),
            new GhostSettingDef(GhostSettingId.FlickerCooldown, "Recarga: Piscar Luz", SettingKind.Seconds, 5, MaxSeconds, 2.5f, 30),
            new GhostSettingDef(GhostSettingId.FlickerDuration, "Duração: Piscar Luz", SettingKind.Seconds, 2.5f, MaxSeconds, 2.5f, 7.5f),
            new GhostSettingDef(GhostSettingId.SabotageCooldown, "Recarga: Sabotar", SettingKind.Seconds, 5, MaxSeconds, 2.5f, 35),
            new GhostSettingDef(GhostSettingId.DoorsCooldown, "Recarga: Portas", SettingKind.Seconds, 5, MaxSeconds, 2.5f, 30),
            new GhostSettingDef(GhostSettingId.MarkBodyCooldown, "Recarga: Sinalizar", SettingKind.Seconds, 5, MaxSeconds, 2.5f, 20),
            new GhostSettingDef(GhostSettingId.HauntCooldown, "Recarga: Assombrar", SettingKind.Seconds, 5, MaxSeconds, 2.5f, 30),
            new GhostSettingDef(GhostSettingId.HauntDuration, "Duração: Assombrar", SettingKind.Seconds, 2.5f, MaxSeconds, 2.5f, 5),
            new GhostSettingDef(GhostSettingId.AllowSabotage, "Permitir Sabotar", SettingKind.Toggle, 0, 1, 1, 1),
        };

        public static GhostSettingDef Def(GhostSettingId id) => All[(int)id];
    }
}
