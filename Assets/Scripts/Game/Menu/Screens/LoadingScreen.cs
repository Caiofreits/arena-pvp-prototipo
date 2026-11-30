using Arena.Core;
using Arena.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Carregamento: um cartão por jogador (campeão, apelido, nível ou divisão) com a barra de progresso, os dois times
    /// em linhas e, no meio, o mapa votado e uma dica. Enquanto aparece, o mapa é montado atrás.
    /// </summary>
    public sealed class LoadingScreen : MenuScreen
    {
        private const float Duration = 2.6f;
        private static readonly string[] Tips =
        {
            "Os guardas do baú só atacam quem compra ou quem bate neles.",
            "A especial libera no nível 4. Segure o botão para mirar.",
            "Arbustos só escondem quem tem o Manto de Cinzas.",
            "Quem morre durante a entrega da compra deixa o item no baú por 20 s.",
            "Os mobs dão mais gold com o passar da partida.",
            "Tocar num inimigo trava a mira nele; arrastar o botão mira à mão.",
        };

        private sealed class CardView
        {
            public Image Bg;
            public RawImage Portrait;
            public Text Champion, Name, Info;
            public RectTransform Fill;
            public float Speed;
        }

        private readonly CardView[] _blue = new CardView[MatchSetup.MaxPlayersPerTeam];
        private readonly CardView[] _red = new CardView[MatchSetup.MaxPlayersPerTeam];
        private Text _map;
        private float _time;
        private bool _mapBuilt, _started;
        private float[] _progress;

        protected override void Build()
        {
            Background(1f);
            for (int i = 0; i < MatchSetup.MaxPlayersPerTeam; i++)
            {
                _blue[i] = Card(i, true);
                _red[i] = Card(i, false);
            }
            var strip = MenuKit.Box(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Mapa");
            MenuKit.Place(strip, Anchor.Center, 0, 0, 2400, 64);
            _map = MenuKit.Label(strip.transform, "", 20, MenuKit.Ink, TextAnchor.MiddleCenter);
            MenuKit.Place(_map, Anchor.Center, 0, 0, 1200, 60);
        }

        private CardView Card(int i, bool blue)
        {
            var v = new CardView();
            v.Bg = MenuKit.Rounded(Root, MenuKit.Panel2, (blue ? "Azul " : "Vermelho ") + i);
            var stripe = MenuKit.Box(v.Bg.transform, blue ? MenuKit.Blue : MenuKit.Red, "Cor", MenuKit.Pill);
            MenuKit.Place(stripe, Anchor.Top, 0, 6, 100, 6);
            v.Portrait = MenuWidgets.Portrait(v.Bg.transform, null);
            MenuKit.Place((RectTransform)v.Portrait.transform.parent, Anchor.Top, 0, 20, 140, 140);
            v.Champion = MenuKit.Label(v.Bg.transform, "", 19, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Place(v.Champion, Anchor.Top, 0, 164, 206, 28);
            v.Name = MenuKit.Label(v.Bg.transform, "", 16, MenuKit.Muted, TextAnchor.MiddleCenter);
            MenuKit.Place(v.Name, Anchor.Top, 0, 192, 206, 22);
            v.Info = MenuKit.Label(v.Bg.transform, "", 14, MenuKit.Gold, TextAnchor.MiddleCenter);
            MenuKit.Place(v.Info, Anchor.Top, 0, 214, 206, 20);
            v.Fill = MenuKit.Bar(v.Bg.transform, blue ? MenuKit.Blue : MenuKit.Red, out var back);
            MenuKit.Place(back, Anchor.Bottom, 0, 10, 180, 8);
            return v;
        }

        protected override void OnShow()
        {
            var pre = M.Pre;
            int per = pre.Setup.PlayersPerTeam;
            const float w = 218f, h = 262f, gap = 14f;
            float total = per * w + (per - 1) * gap;
            var a = AccountStore.Current;
            _progress = new float[pre.Count];
            for (int slot = 0; slot < pre.Count; slot++)
            {
                int team = pre.TeamOf(slot);
                int i = team == 0 ? slot : slot - per;
                var v = team == 0 ? _blue[i] : _red[i];
                Db.Champions.TryGetValue(pre.Picks[slot].ChampionId ?? "", out var c);
                v.Portrait.texture = ChampionPortraits.Get(c);
                v.Portrait.enabled = c != null;
                v.Champion.text = c != null ? c.name.Split(',')[0] : "";
                v.Name.text = pre.Names[slot];
                bool me = slot == PreMatch.PlayerSlot;
                if (me)
                {
                    v.Info.text = pre.Queue == QueueKind.Ranqueada
                        ? RankRules.Label(a.Rank(RankRules.QueueFor(per)))
                        : "Nível " + a.Level;
                }
                else v.Info.text = "Bot";
                v.Bg.color = me ? MenuKit.Hex("26365A") : MenuKit.Panel2;
                v.Speed = 0.55f + (float)pre.Rng.NextDouble() * 0.6f;
                MenuKit.SetBar(v.Fill, 0f);
                MenuKit.Place(v.Bg, team == 0 ? Anchor.Top : Anchor.Bottom, -total / 2f + w / 2f + i * (w + gap), 34, w, h);
            }
            for (int i = 0; i < MatchSetup.MaxPlayersPerTeam; i++)
            {
                _blue[i].Bg.gameObject.SetActive(i < per);
                _red[i].Bg.gameObject.SetActive(i < per);
            }
            var theme = MapThemes.All[Mathf.Clamp(pre.MapIndex, 0, MapThemes.All.Length - 1)];
            _map.text = "<b>" + theme.Name + "</b>  ·  " + pre.Setup.Minutes + " min ou " + pre.Setup.KillTarget + " abates  ·  <color=#98A3BA>Dica: " +
                        Tips[pre.Rng.Next(Tips.Length)] + "</color>";
            _time = 0f;
            _mapBuilt = false;
            _started = false;
        }

        public override bool OnBack() => true;

        public override void Tick(float dt)
        {
            if (_started) return;
            _time += dt;
            var pre = M.Pre;
            int per = pre.Setup.PlayersPerTeam;
            for (int slot = 0; slot < pre.Count; slot++)
            {
                int team = pre.TeamOf(slot);
                var v = team == 0 ? _blue[slot] : _red[slot - per];
                _progress[slot] = Mathf.Min(1f, _progress[slot] + dt * v.Speed);
                MenuKit.SetBar(v.Fill, _progress[slot]);
            }
            // Monta o mapa depois do primeiro quadro, com a tela de carregamento já na frente.
            if (!_mapBuilt && _time > 0.15f)
            {
                _mapBuilt = true;
                M.Bootstrap.ApplySetup(pre.Setup);
                M.Bootstrap.SetMap(pre.MapIndex);
            }
            if (_mapBuilt && _time >= Duration && !MenuCaptures.HoldLoading)
            {
                _started = true;
                MenuSession.Queue = pre.Queue;
                MenuSession.MapIndex = pre.MapIndex;
                M.Bootstrap.StartMatch(pre.ToLineup(Db));
            }
        }
    }
}
