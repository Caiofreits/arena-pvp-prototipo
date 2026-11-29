using Arena.Core.Mobs;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Guardas dos baús ao longo da partida, patrulha dos mobs soltos e grade da névoa de guerra (Caio, 29/11).</summary>
    public class MobsInterativosENevoaTests
    {
        // ---------- Guardas dos baús ----------

        [Test]
        public void LojaComumComecaCom3EChegaA5()
        {
            Assert.AreEqual(3, ShopGuardRules.GuardCount(ShopKind.Comum, 0f));
            Assert.AreEqual(3, ShopGuardRules.GuardCount(ShopKind.Comum, 239f));
            Assert.AreEqual(4, ShopGuardRules.GuardCount(ShopKind.Comum, 240f));
            Assert.AreEqual(4, ShopGuardRules.GuardCount(ShopKind.Comum, 479f));
            Assert.AreEqual(5, ShopGuardRules.GuardCount(ShopKind.Comum, 480f));
            Assert.AreEqual(5, ShopGuardRules.GuardCount(ShopKind.Comum, 900f));
        }

        [Test]
        public void LojaMiticaComecaCom4EChegaA5()
        {
            Assert.AreEqual(4, ShopGuardRules.GuardCount(ShopKind.Mitica, 0f));
            Assert.AreEqual(4, ShopGuardRules.GuardCount(ShopKind.Mitica, 479f));
            Assert.AreEqual(5, ShopGuardRules.GuardCount(ShopKind.Mitica, 480f));
        }

        [Test]
        public void GuardasNoInicioFicamEntre3E4ENuncaPassamDe5()
        {
            foreach (ShopKind kind in new[] { ShopKind.Comum, ShopKind.Mitica })
            {
                int start = ShopGuardRules.GuardCount(kind, 0f);
                Assert.That(start, Is.InRange(3, 4), kind.ToString());
                int previous = start;
                for (float t = 0f; t <= 1200f; t += 10f)
                {
                    int n = ShopGuardRules.GuardCount(kind, t);
                    Assert.LessOrEqual(n, ShopGuardRules.MaxGuards);
                    Assert.GreaterOrEqual(n, previous, "o número de guardas só sobe");
                    previous = n;
                }
                Assert.AreEqual(5, ShopGuardRules.MaxGuards);
            }
        }

        // ---------- Patrulha dos mobs soltos ----------

        [Test]
        public void PontoDePatrulhaEhSempreOMesmoParaOMesmoGrupo()
        {
            MobPatrolRules.Waypoint(7, 3, out float ax, out float az);
            MobPatrolRules.Waypoint(7, 3, out float bx, out float bz);
            Assert.AreEqual(ax, bx);
            Assert.AreEqual(az, bz);
            Assert.AreEqual(MobPatrolRules.Pause(7, 3), MobPatrolRules.Pause(7, 3));
        }

        [Test]
        public void PontosDePatrulhaFicamDentroDaAreaENaoNoCentro()
        {
            float min = MobPatrolRules.AreaRadius * MobPatrolRules.MinWaypointFraction - 0.001f;
            float max = MobPatrolRules.AreaRadius * MobPatrolRules.MaxWaypointFraction + 0.001f;
            for (int seed = 1; seed <= 16; seed++)
            for (int i = 0; i < 50; i++)
            {
                MobPatrolRules.Waypoint(seed, i, out float dx, out float dz);
                float d = (float)System.Math.Sqrt(dx * dx + dz * dz);
                Assert.That(d, Is.InRange(min, max), "grupo " + seed + ", ponto " + i);
                Assert.IsTrue(MobPatrolRules.IsInsideArea(dx, dz, 0f));
                float pause = MobPatrolRules.Pause(seed, i);
                Assert.That(pause, Is.InRange(MobPatrolRules.MinPause, MobPatrolRules.MaxPause));
            }
        }

        [Test]
        public void GruposDiferentesPatrulhamCaminhosDiferentes()
        {
            MobPatrolRules.Waypoint(1, 1, out float ax, out float az);
            MobPatrolRules.Waypoint(2, 1, out float bx, out float bz);
            Assert.IsFalse(ax == bx && az == bz);
        }

        [Test]
        public void JogadorDentroDaAreaEhAtacado()
        {
            float r = MobPatrolRules.AreaRadius;
            Assert.IsTrue(MobPatrolRules.IsInsideArea(r - 0.1f, 0f, 0f));
            Assert.IsFalse(MobPatrolRules.IsInsideArea(r + 0.1f, 0f, 0f));
            Assert.IsFalse(MobPatrolRules.IsInsideArea(1f, 1f, 2f), "em cima do platô não conta");
        }

        [Test]
        public void AcampamentoAtacaQuemChegaPertoMasDaParaPassarAoLado()
        {
            float r = MobPatrolRules.CampAggroRadius;
            Assert.Less(r, MobPatrolRules.AreaRadius, "acampamento reage mais perto que o grupo solto");
            Assert.IsTrue(MobPatrolRules.IsInside(r - 0.1f, 0f, 0f, r));
            Assert.IsFalse(MobPatrolRules.IsInside(r + 0.1f, 0f, 0f, r));
            Assert.IsFalse(MobPatrolRules.IsInside(0f, 0f, 2f, r), "em outro nível não conta");
        }

        [Test]
        public void MobDesisteDepoisDe3SegundosSemContato()
        {
            Assert.AreEqual(3f, MobAggroRules.ChaseSeconds);
            Assert.IsFalse(MobAggroRules.ShouldDrop(2.9f, 5f), "ainda persegue");
            Assert.IsTrue(MobAggroRules.ShouldDrop(3f, 5f), "3 s sem contato: volta");
            Assert.IsTrue(MobAggroRules.ShouldDrop(0f, MobAggroRules.MaxChaseFromHome + 0.1f), "longe demais de casa: volta");
        }

        [Test]
        public void NaLutaOMobVaiNoJogadorMaisPerto()
        {
            Assert.IsTrue(MobAggroRules.ShouldSwitch(5f, 2f), "o outro está bem mais perto: troca");
            Assert.IsFalse(MobAggroRules.ShouldSwitch(2.5f, 2f), "quase a mesma distância: não fica trocando");
            Assert.IsFalse(MobAggroRules.ShouldSwitch(20f, MobAggroRules.EngageRadius + 0.5f), "fora do raio da luta: não troca");
        }

        // ---------- Névoa de guerra ----------

        private static FogOfWarGrid Arena120x60() => new FogOfWarGrid(-60f, -30f, 120f, 60f);

        [Test]
        public void GradeTemUmaCelulaPorMetro()
        {
            var g = Arena120x60();
            Assert.AreEqual(120, g.Columns);
            Assert.AreEqual(60, g.Rows);
            Assert.AreEqual(-1, g.IndexAt(61f, 0f), "fora do mapa");
            Assert.AreEqual(0, g.IndexAt(-59.9f, -29.9f));
        }

        [Test]
        public void AliadoEnxergaAte12Metros()
        {
            var g = Arena120x60();
            g.Reveal(0.5f, 0.5f, 0f);
            Assert.IsTrue(g.IsVisibleAt(0.5f, 0.5f));
            Assert.IsTrue(g.IsVisibleAt(10.5f, 0.5f));
            Assert.IsTrue(g.IsVisibleAt(0.5f, -9.5f));
            Assert.IsFalse(g.IsVisibleAt(14.5f, 0.5f));
            Assert.IsFalse(g.IsVisibleAt(30.5f, 20.5f));
        }

        [Test]
        public void ParedeCortaAVisaoMasApareceElaMesma()
        {
            var g = Arena120x60();
            // Parede de 1 m de espessura em x = 5, de z = -3 a z = 3.
            for (float z = -2.5f; z <= 2.5f; z += 1f) g.SetBlocked(g.IndexAt(5.5f, z), true);
            g.Reveal(0.5f, 0.5f, 0f);
            Assert.IsTrue(g.IsVisibleAt(5.5f, 0.5f), "a parede aparece");
            Assert.IsFalse(g.IsVisibleAt(8.5f, 0.5f), "atrás da parede é névoa");
            Assert.IsTrue(g.IsVisibleAt(0.5f, 8.5f), "para o lado continua vendo");
        }

        [Test]
        public void AltoDoPlatoSoApareceDePerto()
        {
            var g = Arena120x60();
            g.SetHeight(g.IndexAt(2.5f, 0.5f), 1f);
            g.SetHeight(g.IndexAt(8.5f, 0.5f), 1f);
            g.Reveal(0.5f, 0.5f, 0f);
            Assert.IsTrue(g.IsVisibleAt(2.5f, 0.5f), "a 2 m (até 3 m) o alto aparece");
            Assert.IsFalse(g.IsVisibleAt(8.5f, 0.5f), "a 8 m o alto fica na névoa");
            Assert.IsTrue(g.IsVisibleAt(9.5f, 0.5f), "o chão de baixo atrás continua visível");
        }

        [Test]
        public void ClearVoltaTudoParaANevoa()
        {
            var g = Arena120x60();
            g.Reveal(0.5f, 0.5f, 0f);
            g.Clear();
            Assert.IsFalse(g.IsVisibleAt(0.5f, 0.5f));
        }

        [Test]
        public void TransicaoClareiaAosPoucosEParaQuandoChega()
        {
            var g = new FogOfWarGrid(0f, 0f, 2f, 1f);
            var values = new byte[g.CellCount];
            g.Reveal(0.5f, 0.5f, 0f);
            int i = g.IndexAt(0.5f, 0.5f);
            Assert.IsTrue(g.StepFade(values, 0.5f));
            Assert.That((int)values[i], Is.InRange(100, 160), "metade do caminho");
            Assert.IsTrue(g.StepFade(values, 0.5f));
            Assert.AreEqual(FogOfWarGrid.Seen, values[i]);
            Assert.IsFalse(g.StepFade(values, 0.5f), "nada mudou: não precisa reenviar a textura");
            g.Clear();
            Assert.IsTrue(g.StepFade(values, 1f));
            Assert.AreEqual(0, values[i]);
        }
    }
}
