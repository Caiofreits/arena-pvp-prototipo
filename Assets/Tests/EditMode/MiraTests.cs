using Arena.Core;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    /// <summary>Mira das habilidades arrastando o botão (pedido do Caio, 29/11).</summary>
    public class MiraTests
    {
        private const float Eps = 0.0001f;

        [Test]
        public void ArrastePequeno_EToqueRapido()
        {
            Assert.IsFalse(AimRules.DragToAim(10f, 10f, 120f, out float x, out float y));
            Assert.AreEqual(0f, x, Eps);
            Assert.AreEqual(0f, y, Eps);
            Assert.IsFalse(AimRules.DragToAim(50f, 0f, 0f, out _, out _), "Sem arraste máximo não mira");
        }

        [Test]
        public void ArrasteMira_EmQualquerDirecao()
        {
            Assert.IsTrue(AimRules.DragToAim(-60f, 0f, 120f, out float x, out float y));
            Assert.AreEqual(-0.5f, x, Eps);
            Assert.AreEqual(0f, y, Eps);
            Assert.IsTrue(AimRules.DragToAim(0f, -120f, 120f, out x, out y), "Para trás também vale");
            Assert.AreEqual(-1f, y, Eps);
        }

        [Test]
        public void ArrasteLongo_FicaNoMaximo()
        {
            Assert.IsTrue(AimRules.DragToAim(300f, 400f, 100f, out float x, out float y));
            Assert.AreEqual(0.6f, x, Eps);
            Assert.AreEqual(0.8f, y, Eps);
        }

        [Test]
        public void PontoNoChao_Entre20e100PorCentoDoAlcance()
        {
            Assert.AreEqual(1.6f, AimRules.PointDistance(8f, 0f), Eps);
            Assert.AreEqual(4f, AimRules.PointDistance(8f, 0.5f), Eps);
            Assert.AreEqual(8f, AimRules.PointDistance(8f, 3f), Eps);
        }
    }
}
