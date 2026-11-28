using Arena.Core;
using Arena.Core.Data;
using NUnit.Framework;

namespace Arena.Core.Tests
{
    public class ProfileTests
    {
        [Test]
        public void RecompensaPorResultado()
        {
            Assert.AreEqual(120, ProfileRules.MatchReward(MatchOutcome.Vitoria, true));
            Assert.AreEqual(100, ProfileRules.MatchReward(MatchOutcome.Vitoria, false));
            Assert.AreEqual(90, ProfileRules.MatchReward(MatchOutcome.Empate, true));
            Assert.AreEqual(70, ProfileRules.MatchReward(MatchOutcome.Derrota, true));
            Assert.AreEqual(60, ProfileRules.MatchReward(MatchOutcome.Derrota, false));
            Assert.AreEqual(0, ProfileRules.MatchReward(MatchOutcome.Desistencia, true));
        }

        [Test]
        public void CompraDescontaELibera()
        {
            var p = new PlayerProfile(500);
            Assert.IsTrue(p.Owns("torvak", 0));
            Assert.IsFalse(p.Owns("nyra", 450));
            Assert.IsTrue(p.Buy("nyra", 450));
            Assert.AreEqual(50, p.Currency);
            Assert.IsTrue(p.Owns("nyra", 450));
            Assert.IsFalse(p.Buy("nyra", 450), "não compra duas vezes");
            Assert.IsFalse(p.Buy("art", 450), "sem saldo");
            Assert.AreEqual(50, p.Currency);
        }

        [Test]
        public void ValoresDaEssenciaSaoOsDoGdd()
        {
            // GDD, "Loja de personagens": 60 por partida, +40 vitória (+20 empate), +20 MVP, +10 destaque do perdedor; conta começa com 500.
            Assert.AreEqual("Essência", ProfileRules.CurrencyName);
            Assert.AreEqual(500, ProfileRules.StartingCurrency);
            Assert.AreEqual(60, ProfileRules.MatchBase);
            Assert.AreEqual(40, ProfileRules.WinBonus);
            Assert.AreEqual(20, ProfileRules.DrawBonus);
            Assert.AreEqual(20, ProfileRules.MvpBonus);
            Assert.AreEqual(10, ProfileRules.HighlightBonus);
        }

        [Test]
        public void EmpateSemDestaqueEDesistenciaSemDestaque()
        {
            Assert.AreEqual(80, ProfileRules.MatchReward(MatchOutcome.Empate, false));
            Assert.AreEqual(0, ProfileRules.MatchReward(MatchOutcome.Desistencia, false), "Quem desiste não ganha nada");
        }

        [Test]
        public void ContaNovaTem500ESoTorvakLiberado()
        {
            var p = new PlayerProfile(ProfileRules.StartingCurrency);
            Assert.AreEqual(500, p.Currency);
            CollectionAssert.IsEmpty(p.Owned);
            Assert.IsTrue(p.Owns("torvak", 0), "Torvak custa 0 e vem liberado");
            Assert.IsFalse(p.Owns("nyra", 450));
            Assert.IsFalse(p.Owns("art", 450));
            Assert.IsTrue(p.CanBuy("nyra", 450));
            Assert.IsTrue(p.CanBuy("art", 450));
        }

        [Test]
        public void CompraComSaldoExatoZeraAConta()
        {
            var p = new PlayerProfile(450);
            Assert.IsTrue(p.Buy("art", 450));
            Assert.AreEqual(0, p.Currency);
            Assert.IsTrue(p.Owns("art", 450));
        }

        [Test]
        public void SaldoInsuficienteNaoAlteraAConta()
        {
            var p = new PlayerProfile(449);
            Assert.IsFalse(p.CanBuy("nyra", 450));
            Assert.IsFalse(p.Buy("nyra", 450));
            Assert.AreEqual(449, p.Currency);
            Assert.IsFalse(p.Owns("nyra", 450));
            CollectionAssert.IsEmpty(p.Owned);

            var vazia = new PlayerProfile(0);
            Assert.IsFalse(vazia.Buy("art", 450));
            Assert.AreEqual(0, vazia.Currency);
        }

        [Test]
        public void SegundaCompraDoMesmoPersonagemNaoCobra()
        {
            var p = new PlayerProfile(1000);
            Assert.IsTrue(p.Buy("nyra", 450));
            Assert.IsFalse(p.CanBuy("nyra", 450));
            Assert.IsFalse(p.Buy("nyra", 450));
            Assert.AreEqual(550, p.Currency);
            Assert.IsTrue(p.Buy("art", 450), "Com saldo, compra o outro normalmente");
            Assert.AreEqual(100, p.Currency);
        }

        [Test]
        public void PersonagemGratisNaoPrecisaSerComprado()
        {
            var p = new PlayerProfile(0);
            Assert.IsTrue(p.Owns("torvak", 0), "Grátis mesmo com saldo 0");
            Assert.IsFalse(p.CanBuy("torvak", 0));
            Assert.IsFalse(p.Buy("torvak", 0), "Nada a comprar");
            Assert.AreEqual(0, p.Currency);
            CollectionAssert.IsEmpty(p.Owned, "Grátis não entra na lista salva");

            // Preço negativo (dado errado no JSON) também conta como liberado e nunca dá moeda.
            Assert.IsTrue(p.Owns("x", -10));
            Assert.IsFalse(p.Buy("x", -10));
            Assert.AreEqual(0, p.Currency);
        }

        [Test]
        public void GanhoIgnoraZeroENegativo()
        {
            var p = new PlayerProfile(100);
            p.Earn(0);
            p.Earn(-50);
            Assert.AreEqual(100, p.Currency);
            p.Earn(ProfileRules.MatchReward(MatchOutcome.Desistencia, true));
            Assert.AreEqual(100, p.Currency);
            p.Earn(1);
            Assert.AreEqual(101, p.Currency);
        }

        [Test]
        public void SaldoNegativoAoCarregarViraZero()
        {
            Assert.AreEqual(0, new PlayerProfile(-10).Currency);
            Assert.AreEqual(0, new PlayerProfile(0).Currency);
        }

        [Test]
        public void VitoriaComMvpEDerrotaComDestaqueSomamNaConta()
        {
            var p = new PlayerProfile(ProfileRules.StartingCurrency);
            p.Earn(ProfileRules.MatchReward(MatchOutcome.Vitoria, true));
            Assert.AreEqual(620, p.Currency, "500 + 60 + 40 + 20");
            p.Earn(ProfileRules.MatchReward(MatchOutcome.Derrota, true));
            Assert.AreEqual(690, p.Currency, "+ 60 + 10 do destaque do perdedor");
            p.Earn(ProfileRules.MatchReward(MatchOutcome.Derrota, false));
            Assert.AreEqual(750, p.Currency, "+ 60 só da base");
        }

        [Test]
        public void ComprarOsDoisPagosExigeJogar()
        {
            var p = new PlayerProfile(ProfileRules.StartingCurrency);
            Assert.IsTrue(p.Buy("nyra", 450));
            Assert.AreEqual(50, p.Currency);
            Assert.IsFalse(p.CanBuy("art", 450), "500 iniciais não pagam os dois");

            // 4 vitórias com MVP: 50 + 4 × 120 = 530.
            for (int i = 0; i < 4; i++) p.Earn(ProfileRules.MatchReward(MatchOutcome.Vitoria, true));
            Assert.AreEqual(530, p.Currency);
            Assert.IsTrue(p.Buy("art", 450));
            Assert.AreEqual(80, p.Currency);
        }

        [Test]
        public void ContaSalvaERecarregadaFicaIgual()
        {
            var original = new PlayerProfile(1000);
            original.Buy("nyra", 450);
            original.Buy("art", 450);
            original.Earn(120);

            var recarregada = new PlayerProfile(original.Currency, original.Owned);
            Assert.AreEqual(220, recarregada.Currency);
            CollectionAssert.AreEquivalent(new[] { "nyra", "art" }, recarregada.Owned);
            Assert.IsTrue(recarregada.Owns("nyra", 450));
            Assert.IsFalse(recarregada.Buy("art", 450), "Liberado continua liberado depois de recarregar");
        }

        [Test]
        public void CarregarIgnoraIdsVaziosNulosERepetidos()
        {
            // O ProfileStore guarda "id1,id2"; conta nova salva "" e "".Split(',') vira [""].
            CollectionAssert.IsEmpty(new PlayerProfile(500, "".Split(',')).Owned);
            CollectionAssert.IsEmpty(new PlayerProfile(500, null).Owned);
            CollectionAssert.IsEmpty(new PlayerProfile(500, new string[] { null, "" }).Owned);

            var p = new PlayerProfile(500, "nyra,,nyra".Split(','));
            CollectionAssert.AreEquivalent(new[] { "nyra" }, p.Owned);
        }

        [Test]
        [Ignore("Bug relatado: Buy aceita id nulo ou vazio e desconta a moeda (o construtor descarta esses ids). Tirar o Ignore quando corrigir.")]
        public void CompraComIdVazioNaoDescontaMoeda()
        {
            var p = new PlayerProfile(500);
            Assert.IsFalse(p.Buy("", 450));
            Assert.IsFalse(p.Buy(null, 450));
            Assert.AreEqual(500, p.Currency);
        }
    }

    /// <summary>Campos novos do JSON de personagem (preço, modelo 3D, animação dos golpes).</summary>
    public class ChampionDataTests
    {
        [Test]
        public void CamposNovosSaoOpcionaisEComecamVazios()
        {
            var champion = new ChampionData();
            Assert.AreEqual(0, champion.price, "Sem \"price\" o personagem fica grátis");
            Assert.IsNull(champion.model);

            Assert.IsNull(new AbilityData().vfx);
            Assert.IsNull(new BasicAttackData().vfx);
            Assert.AreEqual(0, new ChampionFile().order);

            var vfx = new VfxData();
            Assert.IsNull(vfx.color);
            Assert.IsNull(vfx.accent);
            Assert.IsNull(vfx.pose);
            Assert.IsNull(vfx.swing);
            Assert.IsNull(vfx.impact);
            Assert.IsFalse(vfx.trail);
            Assert.AreEqual(0, vfx.particles, "0 = padrão do efeito");
            Assert.AreEqual(0f, vfx.shake, 0.0001f);
            Assert.AreEqual(0f, vfx.scale, 0.0001f, "0 = a camada do jogo usa a escala padrão 1");

            var model = new ModelData();
            Assert.AreEqual(0f, model.height, 0.0001f);
            Assert.IsNull(model.parts);

            var part = new ModelPartData();
            Assert.IsNull(part.pos);
            Assert.IsNull(part.scale);
            Assert.IsNull(part.rot);
            Assert.IsNull(part.bone);
        }

        [Test]
        public void PrecoDoJsonDecideOQueVemLiberado()
        {
            var torvak = new ChampionData { id = "torvak", price = 0 };
            var nyra = new ChampionData { id = "nyra", price = 450 };
            var art = new ChampionData { id = "art", price = 450 };
            var p = new PlayerProfile(ProfileRules.StartingCurrency);

            Assert.IsTrue(p.Owns(torvak.id, torvak.price));
            Assert.IsFalse(p.Owns(nyra.id, nyra.price));
            Assert.IsFalse(p.Owns(art.id, art.price));
            Assert.IsTrue(p.Buy(nyra.id, nyra.price));
            Assert.AreEqual(50, p.Currency);
        }

        [Test]
        public void BancoDeDadosGuardaPrecoModeloEAnimacao()
        {
            var golpe = new AbilityData { id = "nyra_passo_sombrio", vfx = new VfxData { pose = "lunge", trail = true, scale = 1.2f } };
            var nyra = new ChampionData
            {
                id = "nyra",
                price = 450,
                basicAttack = new BasicAttackData { vfx = new VfxData { swing = "arc" } },
                model = new ModelData
                {
                    height = 1.8f,
                    parts = new[] { new ModelPartData { name = "tronco", shape = "capsule", bone = "tronco", pos = new[] { 0f, 1f, 0f } } },
                },
            };
            var db = GameDatabase.Build(null, new ChampionList { champions = new[] { nyra }, abilities = new[] { golpe } });

            var lida = db.Champions["nyra"];
            Assert.AreEqual(450, lida.price);
            Assert.AreEqual(1.8f, lida.model.height, 0.0001f);
            Assert.AreEqual(1, lida.model.parts.Length);
            Assert.AreEqual("tronco", lida.model.parts[0].bone);
            Assert.AreEqual("arc", lida.basicAttack.vfx.swing);

            var habilidade = db.Ability("nyra_passo_sombrio");
            Assert.AreEqual("lunge", habilidade.vfx.pose);
            Assert.IsTrue(habilidade.vfx.trail);
            Assert.AreEqual(1.2f, habilidade.vfx.scale, 0.0001f);
        }

        [Test]
        public void BancoDeDadosVazioEHabilidadeInexistente()
        {
            var db = GameDatabase.Build(null, null);
            Assert.AreEqual(0, db.Champions.Count);
            Assert.AreEqual(0, db.Items.Count);
            Assert.IsNull(db.Ability(null));
            Assert.IsNull(db.Ability(""));
            Assert.IsNull(db.Ability("nao_existe"));
            Assert.IsFalse(db.Champions.ContainsKey("nao_existe"));
        }
    }
}
