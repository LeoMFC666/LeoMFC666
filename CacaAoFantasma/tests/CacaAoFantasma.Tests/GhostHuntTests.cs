using System;
using System.Collections.Generic;
using System.Linq;
using CacaAoFantasma.Core.GhostHunt;
using Xunit;

namespace CacaAoFantasma.Tests
{
    public class NameMatcherTests
    {
        private static readonly NamedPlayer[] Imps = { new NamedPlayer(1, "Fulano"), new NamedPlayer(2, "Beltrano"), new NamedPlayer(3, "Ana") };

        [Theory]
        [InlineData("o impostor é Fulano")]
        [InlineData("o impostor é FULANO!!!")]
        [InlineData("o impostor é fulano.")]
        [InlineData("o impostor é f.u.l.a.n.o")]
        [InlineData("o impostor é ful-ano")]
        [InlineData("o impostor é Fúlano")]
        [InlineData("FuLaNo")]
        public void ReconheceNome_SemImportarCaixaAcentoOuPontuacao(string msg)
        {
            var m = NameMatcher.Find(msg, Imps);
            Assert.Single(m);
            Assert.Equal(1, m[0].PlayerId);
        }

        [Theory]
        [InlineData("comi banana hoje")]   // "ana" dentro de outra palavra não conta
        [InlineData("fulanos")]            // nome + letras a mais não conta
        [InlineData("ninguém suspeito")]
        public void NaoReconhece_FalsoPositivo(string msg) => Assert.Empty(NameMatcher.Find(msg, Imps));

        [Fact]
        public void NomeComPontuacaoNoJogo_EhReconhecido()
        {
            var p = new[] { new NamedPlayer(5, "Zap.Zyn!") };
            Assert.Single(NameMatcher.Find("foi o zapzyn", p));
            Assert.Single(NameMatcher.Find("foi o ZAP ZYN", p));
        }

        [Fact]
        public void NomeComRichText_EhReconhecido()
        {
            var p = new[] { new NamedPlayer(5, "<color=#ff0000>Rubi</color>") };
            Assert.Single(NameMatcher.Find("rubi matou", p));
        }

        [Fact]
        public void Substitui_SoOsTrechosCitados()
        {
            string msg = "Fulano e B.E.L.T.R.A.N.O mataram";
            var m = NameMatcher.Find(msg, Imps);
            Assert.Equal("* e * mataram", NameMatcher.Replace(msg, m, "*"));
        }

        [Fact]
        public void Canonical_IgnoraCaixaEPontuacao()
        {
            Assert.Equal(NameMatcher.Canonical("Olá, Mundo!"), NameMatcher.Canonical("ola mundo"));
        }

        [Fact]
        public void NomeVazioOuSoSimbolos_NaoQuebra()
        {
            var p = new[] { new NamedPlayer(1, "!!!"), new NamedPlayer(2, "") };
            Assert.Empty(NameMatcher.Find("!!! qualquer", p));
        }
    }

    public class SpiritMessageTests
    {
        private static readonly NamedPlayer[] Imps = { new NamedPlayer(1, "Fulano"), new NamedPlayer(2, "Beltrano"), new NamedPlayer(3, "Ciclano") };
        private static readonly RecipientInfo Crew = new RecipientInfo(9, alive: true, connected: true, isImpostor: false);

        [Fact]
        public void UmImpostor_EntregueSemCensura()
        {
            var r = SpiritMessage.Evaluate("o impostor é Fulano", Crew, Imps);
            Assert.True(r.Accepted);
            Assert.Equal("o impostor é Fulano", r.FinalText);
            Assert.Equal(1, r.ImpostorsNamed);
            Assert.False(r.BlockAbilities);
        }

        [Fact]
        public void MesmoImpostorDuasVezes_ContaComoUm()
        {
            var r = SpiritMessage.Evaluate("Fulano! sim, FULANO", Crew, Imps);
            Assert.Equal(1, r.ImpostorsNamed);
            Assert.False(r.Censored);
        }

        [Fact]
        public void DoisImpostores_CensuraEBloqueia()
        {
            var r = SpiritMessage.Evaluate("Fulano e beltrano", Crew, Imps);
            Assert.True(r.Accepted);
            Assert.Equal("* e *", r.FinalText);
            Assert.True(r.BlockAbilities);
        }

        [Fact]
        public void TresImpostores_ComPontuacao_CensuraTodosEBloqueia()
        {
            var r = SpiritMessage.Evaluate("F.U.L.A.N.O, Beltrano e ciclano!", Crew, Imps);
            Assert.Equal("*, * e *!", r.FinalText);
            Assert.Equal(3, r.ImpostorsNamed);
            Assert.True(r.BlockAbilities);
        }

        [Fact]
        public void NomeDeTripulante_NaoEhCensurado()
        {
            var r = SpiritMessage.Evaluate("Fulano matou Joao", Crew, Imps);
            Assert.Equal("Fulano matou Joao", r.FinalText);
        }

        [Theory]
        [InlineData(false, true, false)]  // morto
        [InlineData(true, false, false)]  // desconectado
        [InlineData(true, true, true)]    // impostor
        public void DestinatarioInvalido_Recusa(bool alive, bool connected, bool imp)
        {
            var r = SpiritMessage.Evaluate("oi", new RecipientInfo(9, alive, connected, imp), Imps);
            Assert.Equal(GhostReject.InvalidRecipient, r.Reject);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("?!...")]
        public void Vazia_Recusa(string t) => Assert.Equal(GhostReject.EmptyMessage, SpiritMessage.Evaluate(t, Crew, Imps).Reject);

        [Fact]
        public void LongaDemais_Recusa() =>
            Assert.Equal(GhostReject.MessageTooLong, SpiritMessage.Evaluate(new string('a', 101), Crew, Imps).Reject);

        [Fact]
        public void Duplicada_ParaOMesmoDestinatario_Recusa()
        {
            var st = new GhostHuntState();
            Assert.True(st.RegisterDelivery(9, "Cuidado com Fulano"));
            Assert.Equal(GhostReject.Duplicate, SpiritMessage.Evaluate("cuidado com FULANO!", Crew, Imps, st).Reject);
        }
    }

    public class GhostHuntStateTests
    {
        private static GhostContext Ctx(bool dead = true, bool meeting = false, bool running = true, double now = 100) =>
            new GhostContext(running, meeting, dead, now);

        [Fact]
        public void NaoFantasma_NaoPodeUsarNada()
        {
            var s = new GhostHuntState();
            foreach (GhostAbility a in Enum.GetValues(typeof(GhostAbility)))
                Assert.Equal(GhostReject.NotGhostHunter, s.CheckAbility(7, a, Ctx()));
        }

        [Fact]
        public void Vivo_NaoPodeUsar_Morto_Pode()
        {
            var s = new GhostHuntState(); s.Assign(1);
            Assert.Equal(GhostReject.NotDead, s.CheckAbility(1, GhostAbility.Flicker, Ctx(dead: false)));
            Assert.Equal(GhostReject.None, s.CheckAbility(1, GhostAbility.Flicker, Ctx()));
        }

        [Fact]
        public void Reuniao_E_ForaDaPartida_Bloqueiam()
        {
            var s = new GhostHuntState(); s.Assign(1);
            Assert.Equal(GhostReject.MeetingActive, s.CheckAbility(1, GhostAbility.Doors, Ctx(meeting: true)));
            Assert.Equal(GhostReject.GameNotRunning, s.CheckAbility(1, GhostAbility.Doors, Ctx(running: false)));
        }

        [Fact]
        public void Recarga_Respeitada()
        {
            var s = new GhostHuntState(); s.Assign(1);
            s.Consume(1, GhostAbility.Flicker, 100, 30);
            Assert.Equal(GhostReject.OnCooldown, s.CheckAbility(1, GhostAbility.Flicker, Ctx(now: 129.9)));
            Assert.Equal(30, s.Remaining(1, GhostAbility.Flicker, 100), 3);
            Assert.Equal(GhostReject.None, s.CheckAbility(1, GhostAbility.Flicker, Ctx(now: 130)));
            Assert.Equal(GhostReject.None, s.CheckAbility(1, GhostAbility.Doors, Ctx(now: 101))); // recargas independentes
        }

        [Fact]
        public void Falar_UmaVezPorPartida()
        {
            var s = new GhostHuntState(); s.Assign(1);
            Assert.Equal(GhostReject.None, s.CheckAbility(1, GhostAbility.Speak, Ctx()));
            s.Consume(1, GhostAbility.Speak, 100, 0);
            Assert.Equal(GhostReject.AlreadyUsed, s.CheckAbility(1, GhostAbility.Speak, Ctx(now: 10000)));
        }

        [Fact]
        public void Bloqueio_EhPermanenteParaTodasAsHabilidades()
        {
            var s = new GhostHuntState(); s.Assign(1);
            s.Block(1);
            foreach (GhostAbility a in Enum.GetValues(typeof(GhostAbility)))
                Assert.Equal(GhostReject.Blocked, s.CheckAbility(1, a, Ctx(now: 1e6)));
        }

        [Fact]
        public void Nonce_Repetido_EhRecusado()
        {
            var s = new GhostHuntState(); s.Assign(1);
            Assert.True(s.RegisterNonce(1, 42));
            Assert.False(s.RegisterNonce(1, 42));
            Assert.True(s.RegisterNonce(1, 43));
            Assert.False(s.RegisterNonce(2, 1)); // quem não é fantasma nem registra
        }

        [Fact]
        public void Reset_LimpaTudoEntrePartidas()
        {
            var s = new GhostHuntState(); s.Assign(1); s.Block(1); s.RegisterDelivery(2, "x");
            s.Reset();
            Assert.False(s.IsGhostHunter(1));
            Assert.False(s.WasDelivered(2, "x"));
        }

        [Fact]
        public void TodoRejectTemTexto()
        {
            foreach (GhostReject r in Enum.GetValues(typeof(GhostReject)))
                Assert.False(string.IsNullOrWhiteSpace(GhostRejectText.Of(r)));
        }
    }

    public class SabotageRulesTests
    {
        private static Func<byte, bool> Map(params byte[] ids) => id => ids.Contains(id);
        private static readonly Func<byte, bool> Skeld = Map(SabotageRules.Electrical, SabotageRules.Reactor, SabotageRules.LifeSupp, SabotageRules.Comms);
        private static readonly Func<byte, bool> Fungle = Map(SabotageRules.Reactor, SabotageRules.Comms, SabotageRules.Mushroom);

        [Fact]
        public void Disponiveis_DependemDoMapa()
        {
            Assert.Equal(new[] { "LUZES", "REATOR", "O2", "COMMS" }, SabotageRules.Available(Skeld).Select(o => o.Label));
            Assert.Equal(new[] { "REATOR", "COMMS", "COGUMELOS" }, SabotageRules.Available(Fungle).Select(o => o.Label));
        }

        [Fact]
        public void Valida_Mapa_Ativa_Recarga()
        {
            Assert.Equal(GhostReject.None, SabotageRules.Check(SabotageRules.Comms, Skeld, false, 0f));
            Assert.Equal(GhostReject.SabotageUnavailable, SabotageRules.Check(SabotageRules.Electrical, Fungle, false, 0f));
            Assert.Equal(GhostReject.SabotageUnavailable, SabotageRules.Check(99, _ => true, false, 0f)); // id inválido
            Assert.Equal(GhostReject.SabotageActive, SabotageRules.Check(SabotageRules.Comms, Skeld, true, 0f)); // sem duplicar
            Assert.Equal(GhostReject.SabotageCooldown, SabotageRules.Check(SabotageRules.Comms, Skeld, false, 5f));
        }

        [Fact]
        public void PiscarLuz_AlternaEVoltaAoNormal()
        {
            Assert.Equal(FlickerCurve.DarkFactor, FlickerCurve.Factor(0, 6));
            Assert.Equal(1f, FlickerCurve.Factor(0.13, 6));
            Assert.Equal(1f, FlickerCurve.Factor(6, 6));
            Assert.Equal(1f, FlickerCurve.Factor(-1, 6));
        }
    }

    /// <summary>Cenários de sala MISTA (jogadores com e sem o mod), simulando o que o host decide.</summary>
    public class SalaMistaTests
    {
        [Fact]
        public void Sorteio_SoEntreTripulantesComMod()
        {
            var modded = new List<byte> { 3, 5 };
            for (int seed = 0; seed < 50; seed++)
            {
                var p = GhostAssignment.Pick(modded, 1, 100, new Random(seed));
                Assert.Single(p);
                Assert.Contains(p[0], modded);
            }
            Assert.Empty(GhostAssignment.Pick(new List<byte>(), 1, 100, new Random(1))); // ninguém com mod: ninguém recebe
            Assert.Empty(GhostAssignment.Pick(modded, 1, 0, new Random(1)));            // chance 0
            Assert.Equal(2, GhostAssignment.Pick(modded, 3, 100, new Random(1)).Distinct().Count()); // não repete
        }

        [Fact]
        public void BoasVindas_Host_MostraUmaVezAoCriar()
        {
            var w = new WelcomeTracker();
            w.EnterRoom("123");
            Assert.True(w.TryShowLocal());
            Assert.False(w.TryShowLocal());
            w.EnterRoom("123");                // mesma sala: nada muda
            Assert.False(w.TryShowLocal());
            w.EnterRoom("999");                // sala nova: mostra de novo
            Assert.True(w.TryShowLocal());
        }

        [Fact]
        public void BoasVindas_HostCumprimentaSoQuemNaoTemMod_UmaVez()
        {
            var w = new WelcomeTracker();
            w.EnterRoom("123");
            w.OnPlayerJoined(10, 0);   // sem mod
            w.OnPlayerJoined(11, 0);   // com mod
            w.OnPlayerJoined(12, 0);   // sem mod, ainda carregando
            Func<int, bool> modded = id => id == 11;
            Func<int, bool> ready = id => id != 12;

            Assert.Empty(w.DueGreetings(1.0, 3.0, modded, ready));                    // espera o handshake
            Assert.Equal(new[] { 10 }, w.DueGreetings(3.5, 3.0, modded, ready));      // só o sem mod
            Assert.Empty(w.DueGreetings(10, 3.0, modded, ready));                     // nunca duplica
            Assert.Equal(new[] { 12 }, w.DueGreetings(10, 3.0, modded, _ => true));   // quando ficar pronto
            w.OnPlayerJoined(10, 20);  // reentrada sem ter saído: já cumprimentado
            Assert.Empty(w.DueGreetings(30, 3.0, modded, _ => true));
            w.OnPlayerLeft(10); w.OnPlayerJoined(10, 40); // saiu e voltou: cumprimenta de novo
            Assert.Equal(new[] { 10 }, w.DueGreetings(50, 3.0, modded, _ => true));
        }

        [Fact]
        public void BoasVindas_ClienteComMod_DescartaCopiaDoChat()
        {
            var w = new WelcomeTracker();
            w.EnterRoom("1");
            Assert.True(w.TryShowLocal());
            Assert.True(w.IsDuplicateIncoming(WelcomeTracker.Text));
            Assert.False(w.IsDuplicateIncoming("outra mensagem"));
        }

        [Fact]
        public void BoasVindas_TextoExato()
        {
            Assert.Equal("OLÁ, SEJA BEM VINDO A ESSE MOD, APROVEITE, CRIADO POR ZAPZYN", WelcomeTracker.Text);
        }

        [Fact]
        public void Criador_PorNome_OuPorFriendCode()
        {
            Assert.True(CreatorIdentity.IsCreator("ZAPZYN", null, ""));
            Assert.True(CreatorIdentity.IsCreator("zap.zyn", null, null));
            Assert.False(CreatorIdentity.IsCreator("Outro", null, ""));
            Assert.True(CreatorIdentity.IsCreator("qualquer", "zapzyn#1234", "ZapZyn#1234"));
            Assert.False(CreatorIdentity.IsCreator("ZAPZYN", "falso#0000", "zapzyn#1234")); // com friend code, nome não basta
            string once = CreatorIdentity.WithTag("ZAPZYN");
            Assert.Equal(once, CreatorIdentity.WithTag(once)); // idempotente
            Assert.StartsWith("ZAPZYN", once);                 // nome original preservado
        }

        [Fact]
        public void FluxoCompleto_FalarComTresImpostores_BloqueiaTudo()
        {
            var st = new GhostHuntState(); st.Assign(4);
            var ctx = new GhostContext(true, false, true, 50);
            var imps = new[] { new NamedPlayer(1, "Rosa"), new NamedPlayer(2, "Azul"), new NamedPlayer(3, "Verde") };
            Assert.Equal(GhostReject.None, st.CheckAbility(4, GhostAbility.Speak, ctx));
            var r = SpiritMessage.Evaluate("rosa, AZUL e verde!", new RecipientInfo(6, true, true, false), imps, st);
            Assert.True(r.Accepted);
            st.RegisterDelivery(6, r.FinalText);
            st.Consume(4, GhostAbility.Speak, 50, 0);
            if (r.BlockAbilities) st.Block(4);
            Assert.Equal("*, * e *!", r.FinalText);
            Assert.Equal(GhostReject.Blocked, st.CheckAbility(4, GhostAbility.Flicker, new GhostContext(true, false, true, 9999)));
        }
    }
}

namespace CacaAoFantasma.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using CacaAoFantasma.Core.GhostHunt;
    using Xunit;

    public class GhostSettingsTests
    {
        [Fact]
        public void Quantidade_VaiDe0A15()
        {
            var d = GhostSettings.Def(GhostSettingId.Count);
            Assert.Equal(0, d.Min); Assert.Equal(15, d.Max);
            float v = 0; for (int i = 0; i < 40; i++) v = d.Next(v, +1);
            Assert.Equal(15, v);                         // + não passa de 15
            Assert.False(d.CanIncrease(15));
            for (int i = 0; i < 40; i++) v = d.Next(v, -1);
            Assert.Equal(0, v);
            Assert.Equal(15, d.Clamp(99));
        }

        [Fact]
        public void TodosOsTempos_NoMaximo35s_PassoDe2e5()
        {
            foreach (var d in GhostSettings.All.Where(x => x.Kind == SettingKind.Seconds))
            {
                Assert.Equal(35f, d.Max);
                Assert.Equal(2.5f, d.Step);
                Assert.Equal(35f, d.Clamp(300));          // config antiga com 45 s / 300 s vira 35 s
                float v = d.Min; for (int i = 0; i < 50; i++) v = d.Next(v, +1);
                Assert.Equal(35f, v);
                Assert.InRange(d.Default, d.Min, d.Max);
                Assert.Equal(d.Default, d.Clamp(d.Default));
            }
        }

        [Fact]
        public void Chance_DeDezEmDez()
        {
            var d = GhostSettings.Def(GhostSettingId.Chance);
            Assert.Equal(60, d.Next(50, +1));
            Assert.Equal(100, d.Next(100, +1));
            Assert.Equal("60%", d.Format(60));
        }

        [Fact]
        public void Formatos()
        {
            Assert.Equal("17.5s", GhostSettings.Def(GhostSettingId.FlickerCooldown).Format(17.5f));
            Assert.Equal("35s", GhostSettings.Def(GhostSettingId.FlickerCooldown).Format(35f));
            Assert.Equal("15", GhostSettings.Def(GhostSettingId.Count).Format(15));
            Assert.Equal("Sim", GhostSettings.Def(GhostSettingId.AllowSabotage).Format(1));
            Assert.Equal(0f, GhostSettings.Def(GhostSettingId.AllowSabotage).Next(1, +1));
        }

        [Fact]
        public void OrdemDaLista_BateComOsIds() // a sincronização host → cliente envia na ordem de All
        {
            for (int i = 0; i < GhostSettings.All.Length; i++) Assert.Equal(i, (int)GhostSettings.All[i].Id);
        }
    }

    public class QuantidadeNaPartidaTests
    {
        private static List<byte> Ids(int n) => Enumerable.Range(0, n).Select(i => (byte)i).ToList();

        [Theory]
        [InlineData(15, 15, 15)]   // 15 escolhidos, 15 candidatos → 15 fantasmas
        [InlineData(15, 14, 14)]   // sala cheia (15) com 1 impostor: no máximo 14 tripulantes
        [InlineData(15, 12, 12)]   // 3 impostores
        [InlineData(5, 14, 5)]
        [InlineData(1, 14, 1)]
        [InlineData(0, 14, 0)]     // 0 = função desligada
        [InlineData(20, 30, 15)]   // nunca passa de 15
        public void ChanceCem_SaiExatamenteAQuantidadePossivel(int count, int candidates, int expected)
        {
            for (int seed = 0; seed < 30; seed++)
            {
                var p = GhostAssignment.Pick(Ids(candidates), count, 100, new Random(seed));
                Assert.Equal(expected, p.Count);
                Assert.Equal(p.Count, p.Distinct().Count()); // ninguém duas vezes
            }
        }

        [Fact]
        public void Chance50_CadaVagaSorteadaSeparadamente()
        {
            int total = 0, runs = 2000;
            for (int seed = 0; seed < runs; seed++) total += GhostAssignment.Pick(Ids(14), 10, 50, new Random(seed)).Count;
            double media = total / (double)runs;
            Assert.InRange(media, 4.6, 5.4); // ~5 de 10 vagas
        }
    }
}
