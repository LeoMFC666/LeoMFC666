using BepInEx.Configuration;

namespace CacaAoFantasma.GhostHunt
{
    /// <summary>
    /// Configurações do Caça ao Fantasma (arquivo do BepInEx: dev.zapzyn.cacaaofantasma.cfg).
    /// As regras e recargas valem as do ANFITRIÃO: ele as envia para o fantasma quando sorteia a função.
    /// </summary>
    internal static class GhostConfig
    {
        public static ConfigEntry<bool> Enabled;
        public static ConfigEntry<int> Chance;
        public static ConfigEntry<int> Count;
        public static ConfigEntry<bool> AllowSabotage;
        public static ConfigEntry<float> FlickerCooldown;
        public static ConfigEntry<float> FlickerDuration;
        public static ConfigEntry<float> SabotageCooldown;
        public static ConfigEntry<float> DoorsCooldown;
        public static ConfigEntry<float> MarkBodyCooldown;
        public static ConfigEntry<float> HauntCooldown;
        public static ConfigEntry<float> HauntDuration;
        public static ConfigEntry<float> HauntSpeedMultiplier;
        public static ConfigEntry<bool> WelcomeEnabled;
        public static ConfigEntry<bool> CreatorBadge;
        public static ConfigEntry<string> CreatorFriendCode;

        public static void Bind(ConfigFile cfg)
        {
            const string g = "CacaAoFantasma";
            Enabled = cfg.Bind(g, "Ativado", true, "Liga/desliga a função Caça ao Fantasma (decisão do anfitrião).");
            Chance = cfg.Bind(g, "ChanceDaFuncao", 100,
                new ConfigDescription("Chance (%) de existir um Caça ao Fantasma na partida.", new AcceptableValueRange<int>(0, 100)));
            Count = cfg.Bind(g, "Quantidade", 1,
                new ConfigDescription("Quantos tripulantes recebem a função (só entre quem tem o mod).", new AcceptableValueRange<int>(1, 3)));
            AllowSabotage = cfg.Bind(g, "PermitirSabotar", true, "Mostra o botão SABOTAR para o fantasma.");
            FlickerCooldown = cfg.Bind(g, "RecargaPiscarLuz", 30f,
                new ConfigDescription("Segundos entre usos do PISCAR LUZ.", new AcceptableValueRange<float>(5f, 300f)));
            FlickerDuration = cfg.Bind(g, "DuracaoPiscarLuz", 6f,
                new ConfigDescription("Segundos que a luz dos impostores fica piscando.", new AcceptableValueRange<float>(1f, 30f)));
            SabotageCooldown = cfg.Bind(g, "RecargaSabotar", 45f,
                new ConfigDescription("Segundos entre sabotagens do fantasma.", new AcceptableValueRange<float>(5f, 300f)));
            DoorsCooldown = cfg.Bind(g, "RecargaPortas", 30f,
                new ConfigDescription("Segundos entre usos do FECHAR PORTAS.", new AcceptableValueRange<float>(5f, 300f)));
            MarkBodyCooldown = cfg.Bind(g, "RecargaSinalizar", 20f,
                new ConfigDescription("Segundos entre usos do SINALIZAR CORPO.", new AcceptableValueRange<float>(5f, 300f)));
            HauntCooldown = cfg.Bind(g, "RecargaAssombrar", 30f,
                new ConfigDescription("Segundos entre usos do ASSOMBRAR.", new AcceptableValueRange<float>(5f, 300f)));
            HauntDuration = cfg.Bind(g, "DuracaoAssombrar", 5f,
                new ConfigDescription("Segundos que o impostor assombrado fica lento.", new AcceptableValueRange<float>(1f, 20f)));
            HauntSpeedMultiplier = cfg.Bind(g, "VelocidadeAssombrado", 0.5f,
                new ConfigDescription("Multiplicador de velocidade do impostor assombrado.", new AcceptableValueRange<float>(0.2f, 1f)));
            WelcomeEnabled = cfg.Bind("BoasVindas", "Ativado", true, "Mostra a mensagem de boas-vindas ao criar/entrar numa sala.");
            CreatorBadge = cfg.Bind("Criador", "MostrarEtiqueta", true, "Mostra a etiqueta CRIADOR DO MOD sob o nome do ZAPZYN.");
            CreatorFriendCode = cfg.Bind("Criador", "FriendCodeDoCriador", "",
                "Friend code do ZAPZYN (ex.: nome#1234). Vazio = reconhece pelo nome 'ZAPZYN' (qualquer um pode usar esse nome).");
        }
    }
}
