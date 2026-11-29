using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace CacaAoFantasma
{
    /// <summary>
    /// CAÇA AO FANTASMA — criado por ZAPZYN. Mod independente (não depende de nenhum outro mod).
    /// Tudo o que é aplicado no jogo está em GhostHunt/*; regras puras em src/Core/GhostHunt (testadas).
    /// </summary>
    [BepInPlugin(Id, Name, Version)]
    public class CacaAoFantasmaPlugin : BasePlugin
    {
        public const string Id = "dev.zapzyn.cacaaofantasma";
        public const string Name = "Caça ao Fantasma";
        public const string Creator = "ZAPZYN";
        public const string Version = "1.0.0";

        internal static BepInEx.Logging.ManualLogSource Logger;

        public override void Load()
        {
            Logger = Log;
            GhostHunt.GhostConfig.Bind(Config);

            // FusionCore/Android: o MonoMod (usado pelo Harmony) precisa de uma pasta de cache interna e gravável.
            using (MonoModAndroidFix.Prepare(Log))
                Harmony.CreateAndPatchAll(typeof(CacaAoFantasmaPlugin).Assembly, Id);
            Log.LogInfo($"{Name} v{Version} carregado — criado por {Creator}.");
        }
    }
}
