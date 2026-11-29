using System;
using System.Collections.Generic;

namespace CacaAoFantasma.Core.GhostHunt
{
    /// <summary>Uma sabotagem que o fantasma pode pedir. Ids = valores de SystemTypes (conferidos no interop do jogo).</summary>
    public readonly struct SabotageOption
    {
        public readonly byte SystemId;
        public readonly string Label;
        public SabotageOption(byte id, string label) { SystemId = id; Label = label; }
    }

    /// <summary>
    /// Quais sabotagens existem e quando podem ser pedidas. O mapa é consultado por "tem esse sistema e ele é ativável"
    /// (ShipStatus.Systems + IActivatable), então cada mapa só oferece o que realmente suporta:
    ///   The Skeld/MIRA: luzes, reator, O2, comunicação · Polus: luzes, laboratório (sísmico), comunicação ·
    ///   Airship: luzes, helicóptero, comunicação · Fungle: reator, comunicação, cogumelos.
    /// Lógica pura: sem dependência do Unity/Among Us.
    /// </summary>
    public static class SabotageRules
    {
        // SystemTypes: Electrical=7, Reactor=3, Laboratory=21, HeliSabotage=58, LifeSupp=8, Comms=14, MushroomMixupSabotage=57
        public const byte Electrical = 7, Reactor = 3, Laboratory = 21, HeliSabotage = 58, LifeSupp = 8, Comms = 14, Mushroom = 57;

        public static readonly SabotageOption[] All =
        {
            new SabotageOption(Electrical, "LUZES"),
            new SabotageOption(Reactor, "REATOR"),
            new SabotageOption(Laboratory, "SÍSMICO"),
            new SabotageOption(HeliSabotage, "COLISÃO"),
            new SabotageOption(LifeSupp, "O2"),
            new SabotageOption(Comms, "COMMS"),
            new SabotageOption(Mushroom, "COGUMELOS"),
        };

        public static bool IsKnown(byte systemId)
        {
            foreach (var o in All) if (o.SystemId == systemId) return true;
            return false;
        }

        public static List<SabotageOption> Available(Func<byte, bool> mapHasActivatable)
        {
            var list = new List<SabotageOption>();
            foreach (var o in All) if (mapHasActivatable(o.SystemId)) list.Add(o);
            return list;
        }

        /// <param name="anyActive">SabotageSystemType.AnyActive (já existe sabotagem em curso).</param>
        /// <param name="sabotageTimer">SabotageSystemType.Timer (recarga global de sabotagens da partida).</param>
        public static GhostReject Check(byte systemId, Func<byte, bool> mapHasActivatable, bool anyActive, float sabotageTimer)
        {
            if (!IsKnown(systemId) || !mapHasActivatable(systemId)) return GhostReject.SabotageUnavailable;
            if (anyActive) return GhostReject.SabotageActive;
            if (sabotageTimer > 0f) return GhostReject.SabotageCooldown;
            return GhostReject.None;
        }
    }

    /// <summary>
    /// Sorteio da função no host, igual às funções do jogo: "quantidade" vagas, e CADA vaga sai com "chance" %.
    /// Só entre tripulantes COM o mod (sem o mod a pessoa não teria os botões). Nunca repete jogador e nunca passa
    /// do número de candidatos (ex.: 15 escolhidos numa sala com 9 tripulantes com mod = 9 fantasmas).
    /// </summary>
    public static class GhostAssignment
    {
        public static List<byte> Pick(IReadOnlyList<byte> moddedCrewmates, int count, int chancePercent, Random rng)
        {
            var picked = new List<byte>();
            if (moddedCrewmates == null || moddedCrewmates.Count == 0 || count <= 0) return picked;
            int chance = Math.Max(0, Math.Min(100, chancePercent));
            var pool = new List<byte>();
            foreach (var id in moddedCrewmates) if (!pool.Contains(id)) pool.Add(id);
            int slots = Math.Min(Math.Min(count, GhostSettings.MaxGhosts), pool.Count);
            for (int slot = 0; slot < slots; slot++)
            {
                if (chance < 100 && rng.Next(100) >= chance) continue;
                int i = rng.Next(pool.Count);
                picked.Add(pool[i]);
                pool.RemoveAt(i);
            }
            return picked;
        }
    }

    /// <summary>Intensidade da luz durante o PISCAR LUZ (1 = normal). Liga/desliga ~4x por segundo e volta ao normal no fim.</summary>
    public static class FlickerCurve
    {
        public const float DarkFactor = 0.15f;
        public static float Factor(double elapsed, double duration)
        {
            if (elapsed < 0 || elapsed >= duration) return 1f;
            int phase = (int)Math.Floor(elapsed * 8.0);  // 8 meias-fases por segundo
            return phase % 2 == 0 ? DarkFactor : 1f;
        }
    }
}
