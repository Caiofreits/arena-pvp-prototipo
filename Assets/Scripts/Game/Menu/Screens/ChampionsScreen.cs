using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Campeões e loja na mesma tela: os que você tem ficam acesos, os outros mostram o preço em Essência. Filtros por
    /// classe, Meus e À venda. Tocar abre a apresentação do campeão. Por enquanto a loja vende só campeões (Caio, 29/11).
    /// </summary>
    public sealed class ChampionsScreen : MenuScreen
    {
        public const int FilterAll = 0;
        public const int FilterForSale = 6;
        private static readonly string[] Filters = { "Todos", "Assassino", "Berserker", "Mago", "Mistos", "Meus", "À venda" };

        private sealed class Card
        {
            public ChampionData Data;
            public Image Bg;
            public Text Price;
            public Image Lock;
        }

        private readonly List<Card> _cards = new List<Card>();
        private readonly Button[] _filterButtons = new Button[7];
        private Text _title, _count;
        private int _filter;
        private ScrollRect _scroll;

        protected override void Build()
        {
            Background();
            _title = Header("Campeões", true);
            _count = MenuKit.Label(Root, "", 17, MenuKit.Muted, TextAnchor.MiddleCenter);
            MenuKit.Place(_count, Anchor.Top, 0, 64, 600, 24);

            var bar = MenuKit.Node(Root, "Filtros");
            MenuKit.Place(bar, Anchor.Top, 0, 96, Filters.Length * 128, 44);
            for (int i = 0; i < Filters.Length; i++)
            {
                int index = i;
                _filterButtons[i] = MenuKit.Button(bar, Filters[i], ButtonKind.Tab, () => SetFilter(index), 17);
                MenuKit.Place(_filterButtons[i], Anchor.TopLeft, i * 128, 0, 120, 44);
            }

            _scroll = MenuKit.Scroll(Root, out var content, new Vector2(172, 218), 14f, 10f);
            MenuKit.Stretch(_scroll, 20, 150, 20, 10);
            foreach (var c in Db.ChampionOrder) _cards.Add(MakeCard(content, c));
        }

        private Card MakeCard(Transform content, ChampionData c)
        {
            var card = new Card { Data = c };
            card.Bg = MenuKit.Rounded(content, MenuKit.Panel, c.id);
            card.Bg.raycastTarget = true;
            var button = card.Bg.gameObject.AddComponent<Button>();
            button.targetGraphic = card.Bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => M.Push<ChampionDetailScreen>().Open(c));
            var portrait = MenuWidgets.Portrait(card.Bg.transform, c);
            MenuKit.Place((RectTransform)portrait.transform.parent, Anchor.Top, 0, 8, 128, 128);
            var name = MenuKit.Label(card.Bg.transform, c.name.Split(',')[0], 18, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Place(name, Anchor.Top, 0, 138, 164, 24);
            var cls = MenuKit.Label(card.Bg.transform, MenuKit.ClassLabel(c), 14, MenuKit.ClassColor(c.championClass), TextAnchor.MiddleCenter);
            MenuKit.Place(cls, Anchor.Top, 0, 162, 164, 20);
            card.Price = MenuKit.Label(card.Bg.transform, "", 16, MenuKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Place(card.Price, Anchor.Bottom, 0, 6, 164, 26);
            card.Lock = MenuKit.Rounded(card.Bg.transform, MenuKit.Alpha(MenuKit.Bg, 0.45f), "Não comprado");
            MenuKit.Place(card.Lock, Anchor.Top, 0, 8, 128, 128);
            return card;
        }

        /// <summary>Abre a tela já num filtro (a Loja da tela inicial abre em À venda).</summary>
        public void SetFilter(int index)
        {
            _filter = Mathf.Clamp(index, 0, Filters.Length - 1);
            for (int i = 0; i < _filterButtons.Length; i++) MenuKit.SetKind(_filterButtons[i], i == _filter ? ButtonKind.TabOn : ButtonKind.Tab);
            _title.text = _filter == FilterForSale ? "Loja de campeões" : "Campeões";
            Refresh();
            _scroll.verticalNormalizedPosition = 1f;
        }

        protected override void OnShow() => Refresh();

        private bool Passes(ChampionData c, bool owned)
        {
            switch (_filter)
            {
                case 1: return c.championClass == "Assassino" || c.secondaryClass == "Assassino";
                case 2: return c.championClass == "Berserker" || c.secondaryClass == "Berserker";
                case 3: return c.championClass == "Mago" || c.secondaryClass == "Mago";
                case 4: return !string.IsNullOrEmpty(c.secondaryClass);
                case 5: return owned;
                case 6: return !owned;
                default: return true;
            }
        }

        private void Refresh()
        {
            int owned = 0;
            int currency = ProfileStore.Current.Currency;
            foreach (var card in _cards)
            {
                bool has = AccountStore.Owns(card.Data);
                if (has) owned++;
                card.Bg.gameObject.SetActive(Passes(card.Data, has));
                card.Lock.gameObject.SetActive(!has);
                card.Price.text = has ? "<color=#5CCB8A>Liberado</color>" :
                    MenuWidgets.Thousands(card.Data.price) + " " + ProfileRules.CurrencyName +
                    (currency < card.Data.price ? "  <color=#98A3BA><size=13>(faltam " + (card.Data.price - currency) + ")</size></color>" : "");
                card.Bg.color = has ? MenuKit.Panel : MenuKit.Alpha(MenuKit.Panel, 0.8f);
            }
            _count.text = owned + " de " + _cards.Count + " campeões liberados" +
                          (ProfileStore.UnlockAllForTesting ? "  <color=#F0AD3C>(teste: todos liberados)</color>" : "");
            RefreshEssence();
        }
    }
}
