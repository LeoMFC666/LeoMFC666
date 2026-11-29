using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace NoVoteDeath
{
    [BepInPlugin(Id, Name, Version)]
    public class NoVoteDeathPlugin : BasePlugin
    {
        public const string Id = "dev.novotedeath.mod";
        public const string Name = "NO VOTE = DEATH";
        public const string Description = "Vote ou seja eliminado!";
        public const string Version = "1.3.0";

        // Configurações (arquivo de config do BepInEx; só o ANFITRIÃO precisa delas, pois só ele decide).
        public static ConfigEntry<bool> Enabled;
        public static ConfigEntry<int> VotingTime;           // segundos; padrão 25 (0 = usa o valor da sala)
        public static ConfigEntry<bool> EliminateNonVoters;
        public static ConfigEntry<bool> ShowWarning;
        public static ConfigEntry<bool> ShowEliminationEffect;
        internal static BepInEx.Logging.ManualLogSource Logger;

        public override void Load()
        {
            Logger = Log;
            Enabled = Config.Bind("Geral", "Ativado", true, "Liga/desliga o modo NO VOTE = DEATH.");
            VotingTime = Config.Bind("Geral", "TempoDeVotacao", 25,
                new ConfigDescription("Segundos de votação (25 = limite máximo configurado).", new AcceptableValueRange<int>(0, 300)));
            EliminateNonVoters = Config.Bind("Geral", "EliminarQuemNaoVotou", true, "Se desligado, ninguém morre.");
            ShowWarning = Config.Bind("Interface", "AvisoAntesDoFim", true, "Avisa quando restam poucos segundos.");
            ShowEliminationEffect = Config.Bind("Interface", "EfeitoVisualDaEliminacao", true, "Mostra a mensagem/efeito ao eliminar.");

            // Caça ao Fantasma (função nova, criador: ZAPZYN). Os patches ficam no mesmo assembly e são aplicados abaixo.
            GhostHunt.GhostConfig.Bind(Config);

            // FusionCore/Android: o MonoMod (usado pelo Harmony) precisa de uma pasta de cache interna e gravável.
            using (MonoModAndroidFix.Prepare(Log))
                Harmony.CreateAndPatchAll(typeof(NoVoteDeathPlugin).Assembly, Id);
            Log.LogInfo($"{Name} v{Version} carregado.");
            Log.LogInfo("Caça ao Fantasma carregado — criado por ZAPZYN.");
        }
    }
}
