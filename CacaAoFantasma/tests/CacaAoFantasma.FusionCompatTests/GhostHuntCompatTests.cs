using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace CacaAoFantasma.FusionCompatTests
{
    /// <summary>
    /// Caça ao Fantasma: confere, contra o interop REAL do Among Us (gerado pelo Il2CppInterop do FusionCore) e contra
    /// as constantes literais do AmongUs.GameLibs.Android, tudo que só falharia dentro do jogo.
    /// </summary>
    public class GhostHuntCompatTests : IClassFixture<Fixture>
    {
        private readonly Fixture _f;
        public GhostHuntCompatTests(Fixture f) => _f = f;

        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        public static IEnumerable<object[]> Patches() => new[]
        {
            "CacaAoFantasma.GhostHunt.HandleRpcPatch", "CacaAoFantasma.GhostHunt.LightRadiusPatch", "CacaAoFantasma.GhostHunt.PickerBeginPatch",
            "CacaAoFantasma.GhostHunt.SpiritChatSendPatch", "CacaAoFantasma.GhostHunt.HudUpdatePatch", "CacaAoFantasma.GhostHunt.GameJoinedPatch",
            "CacaAoFantasma.GhostHunt.PlayerJoinedPatch", "CacaAoFantasma.GhostHunt.PlayerLeftPatch", "CacaAoFantasma.GhostHunt.WelcomeDedupePatch",
            "CacaAoFantasma.GhostHunt.RolesMenuOpenPatch", "CacaAoFantasma.GhostHunt.RolesMenuChangeTabPatch", "CacaAoFantasma.GhostHunt.RolesMenuChancesTabPatch",
            "CacaAoFantasma.GhostHunt.RolesMenuClosePatch", "CacaAoFantasma.GhostHunt.RolesMenuUpdatePatch",
        }.Select(s => new object[] { s });

        /// Mesmo critério do teste do CacaAoFantasma, para Prefix e Postfix: 1 sobrecarga no alvo (na classe ou na base
        /// mais próxima que declara o método), parâmetros injetados com nome e tipo iguais ao original, __result do tipo de retorno.
        [Theory, MemberData(nameof(Patches))]
        public void AlvoDoHarmony_ExisteEParametrosBatem(string patchClass)
        {
            var patch = _f.Plugin.GetType(patchClass, throwOnError: true)!;
            var attr = patch.GetCustomAttributesData().Single(a => a.AttributeType.Name == "HarmonyPatch");
            var target = (Type)attr.ConstructorArguments[0].Value!;
            var name = (string)attr.ConstructorArguments[1].Value!;

            List<MethodInfo> candidates = new();
            for (var t = target; t != null && candidates.Count == 0; t = t.BaseType)
                candidates = t.GetMethods(All).Where(m => m.Name == name).ToList();
            Assert.True(candidates.Count == 1, $"{target.Name}.{name}: {candidates.Count} sobrecargas");
            var original = candidates[0];

            var hooks = new[] { "Prefix", "Postfix" }.Select(n => patch.GetMethod(n, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                .Where(m => m != null).ToList();
            Assert.NotEmpty(hooks);
            foreach (var hook in hooks)
            {
                if (hook!.Name == "Prefix" && hook.ReturnType.Name != "Void") Assert.Equal("System.Boolean", hook.ReturnType.FullName);
                foreach (var p in hook.GetParameters())
                {
                    if (p.Name == "__instance") { Assert.True(p.ParameterType.IsAssignableFrom(target) || p.ParameterType.FullName == target.FullName); continue; }
                    if (p.Name == "__result") { Assert.Equal(original.ReturnType.FullName, p.ParameterType.GetElementType()!.FullName); continue; }
                    var match = original.GetParameters().SingleOrDefault(o => o.Name == p.Name);
                    Assert.True(match != null, $"{hook.Name} de {name} pede '{p.Name}', que não existe em {target.Name}.{name}");
                    Assert.Equal(match!.ParameterType.FullName, p.ParameterType.FullName);
                }
            }
        }

        [Fact]
        public void RpcsDoMod_NaoColidemComAsDoJogo()
        {
            var game = _f.D("RpcCalls").GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => Convert.ToInt32(f.GetRawConstantValue())).ToHashSet();
            var mod = _f.Plugin.GetType("CacaAoFantasma.GhostHunt.GhostRpc", true)!.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Select(f => Convert.ToInt32(f.GetRawConstantValue())).ToList();
            Assert.Equal(11, mod.Count);
            Assert.Empty(mod.Intersect(game));
            Assert.All(mod, v => Assert.InRange(v, 210, 220));
            Assert.Equal(13, Convert.ToInt32(_f.D("RpcCalls").GetField("SendChat")!.GetRawConstantValue())); // chat usado com clientes sem mod
        }

        [Theory]
        [InlineData("Electrical", 7)] [InlineData("Reactor", 3)] [InlineData("Laboratory", 21)] [InlineData("HeliSabotage", 58)]
        [InlineData("LifeSupp", 8)] [InlineData("Comms", 14)] [InlineData("MushroomMixupSabotage", 57)]
        [InlineData("Sabotage", 17)] [InlineData("Doors", 16)]
        public void SystemTypes_UsadosPelasSabotagens_BatemComOJogo(string name, int value)
        {
            Assert.Equal(value, Convert.ToInt32(_f.D("SystemTypes").GetField(name)!.GetRawConstantValue()));
        }

        [Fact]
        public void IconesEmbutidos_ExistemNaDll()
        {
            var res = _f.Plugin.GetManifestResourceNames();
            foreach (var n in new[] { "falar", "piscar_luz", "sabotar", "portas", "sinalizar", "assombrar" })
                Assert.Contains($"CacaAoFantasma.Resources.{n}.png", res);
        }

        [Theory]
        [InlineData("ShipStatus", "UpdateSystem")] [InlineData("ShipStatus", "RpcCloseDoorsOfType")] [InlineData("DoorsSystemType", "GetTimer")]
        [InlineData("ChatController", "AddChatWarning")] [InlineData("ShapeshifterPanel", "SetPlayer")] [InlineData("ActionButton", "SetCoolDown")]
        [InlineData("ActionButton", "OverrideText")] [InlineData("NotificationPopper", "AddDisconnectMessage")] [InlineData("PlayerControl", "GetTruePosition")]
        public void MetodosDoJogoUsados_Existem(string type, string method)
        {
            Assert.NotEmpty(_f.T(type).GetMethods(All).Where(m => m.Name == method));
        }

        /// Modelos e campos do menu de funções do jogo que a aba "Caça ao Fantasma" usa.
        [Theory]
        [InlineData("roleSettingsTabButtonOrigin")] [InlineData("roleSettingsTabParent")] [InlineData("numberOptionOrigin")]
        [InlineData("checkboxOrigin")] [InlineData("AdvancedRolesSettings")] [InlineData("RoleChancesSettings")]
        [InlineData("advancedSettingChildren")] [InlineData("currentTabButton")] [InlineData("roleTabsScroller")] [InlineData("scrollBar")]
        [InlineData("Y_ADVANCED_OFFSET")] [InlineData("X_ADVANCED_START")] [InlineData("Y_ADVANCED_START")] [InlineData("MASK_LAYER")]
        public void MenuDeFuncoes_TemOsCamposUsados(string prop)
        {
            Assert.NotNull(_f.T("RolesSettingsMenu").GetProperty(prop, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic));
        }

        [Fact]
        public void ConstantesDoMenu_SaoEstaticasComValorNoJogo()
        {
            // No GameLibs (fonte do interop) os campos de geometria existem como estáticos: conferimos que não são de instância.
            var t = _f.D("RolesSettingsMenu");
            foreach (var n in new[] { "Y_ADVANCED_OFFSET", "X_ADVANCED_START", "Y_ADVANCED_START", "MASK_LAYER" })
            {
                var f = t.GetField(n, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                Assert.True(f != null, n + " não é estático no jogo");
            }
        }

        [Fact]
        public void Versao_1_1_0()
        {
            var plugin = _f.Plugin.GetType("CacaAoFantasma.CacaAoFantasmaPlugin", true)!;
            Assert.Equal("1.1.0", plugin.GetField("Version")!.GetRawConstantValue());
        }
    }
}
