using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Apresentação do campeão na loja (Caio, 29/11: "na loja teremos apresentação dos personagens, habilidades"):
    /// o modelo 3D grande, que gira com o dedo, nome, classe e estilo, e a lista com ataque básico, as duas habilidades,
    /// a especial e as passivas. Tocar numa habilidade mostra o golpe no modelo. Comprar pede confirmação na própria tela.
    /// </summary>
    public sealed class ChampionDetailScreen : MenuScreen
    {
        private sealed class AbilityRow
        {
            public Image Bg;
            public string Pose;
        }

        private ChampionData _data;
        private ChampionStage _stage;
        private RawImage _stageImage;
        private StageDragArea _drag;
        private Text _name, _class, _description, _buyText, _owned;
        private Button _buy, _favorite;
        private RectTransform _list;
        private ScrollRect _scroll;
        private readonly List<AbilityRow> _rows = new List<AbilityRow>();

        protected override void Build()
        {
            Background();
            Header("Campeão", true);

            var frame = MenuKit.Rounded(Root, MenuKit.Stage, "Vitrine");
            MenuKit.Place(frame, Anchor.TopLeft, 20, 80, 560, 620);
            _stageImage = MenuKit.Raw(frame.transform, null, "Campeão em 3D");
            _stageImage.raycastTarget = true;
            MenuKit.Stretch(_stageImage, 6, 36, 6, 36);
            _drag = _stageImage.gameObject.AddComponent<StageDragArea>();
            var hint = MenuKit.Label(frame.transform, "Arraste para girar · toque numa habilidade para ver o golpe", 14, MenuKit.Muted, TextAnchor.MiddleCenter);
            MenuKit.Place(hint, Anchor.Bottom, 0, 6, 540, 26);
            var prev = MenuKit.Button(frame.transform, "‹", ButtonKind.Ghost, () => Step(-1), 40);
            MenuKit.Place(prev, Anchor.Left, 10, 0, 56, 90);
            var next = MenuKit.Button(frame.transform, "›", ButtonKind.Ghost, () => Step(1), 40);
            MenuKit.Place(next, Anchor.Right, 10, 0, 56, 90);

            var info = MenuKit.Node(Root, "Informações");
            MenuKit.Stretch(info, 600, 80, 20, 20);
            _name = MenuKit.Label(info, "", 34, MenuKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold, "Nome");
            MenuKit.Stretch(_name, 0, 0, 0, 0);
            MenuKit.Place(_name, Anchor.TopLeft, 0, 0, 660, 44);
            _class = MenuKit.Label(info, "", 18, MenuKit.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, "Classe");
            MenuKit.Place(_class, Anchor.TopLeft, 0, 44, 660, 26);
            _description = MenuKit.Label(info, "", 17, MenuKit.Ink, TextAnchor.UpperLeft, FontStyle.Normal, "Estilo");
            MenuKit.Place(_description, Anchor.TopLeft, 0, 74, 660, 48);

            _scroll = MenuKit.Scroll(info, out _list, Vector2.zero, 8f, 2f);
            MenuKit.Stretch(_scroll, 0, 128, 0, 92);

            _owned = MenuKit.Label(info, "", 18, MenuKit.Green, TextAnchor.MiddleLeft, FontStyle.Bold, "Situação");
            MenuKit.Place(_owned, Anchor.BottomLeft, 0, 18, 260, 50);
            _favorite = MenuKit.Button(info, "Definir como favorito", ButtonKind.Normal, MakeFavorite, 18);
            MenuKit.Place(_favorite, Anchor.BottomRight, 330, 6, 250, 72);
            _buy = MenuKit.Button(info, "", ButtonKind.Primary, Buy, 24);
            MenuKit.Place(_buy, Anchor.BottomRight, 0, 0, 320, 80);
            _buyText = MenuKit.TextOf(_buy);
        }

        public void Open(ChampionData c)
        {
            _data = c;
            if (Visible) Fill();
        }

        protected override void OnShow()
        {
            _stage = M.Stage(0);
            _stage.AutoPoses = true;
            _stage.Acquire();
            _stageImage.texture = _stage.Texture;
            _drag.Stage = _stage;
            Fill();
        }

        protected override void OnHide()
        {
            if (_stage != null) _stage.Release();
        }

        private void Step(int delta)
        {
            var order = Db.ChampionOrder;
            int i = order.IndexOf(_data);
            _data = order[((i + delta) % order.Count + order.Count) % order.Count];
            Fill();
        }

        private void Fill()
        {
            var c = _data ?? AccountStore.Favorite(Db);
            _data = c;
            if (c == null) return;
            _stage.Show(c);
            _name.text = c.name;
            _class.text = "<color=#" + ColorUtility.ToHtmlStringRGB(MenuKit.ClassColor(c.championClass)) + ">" + MenuKit.ClassLabel(c) +
                          "</color>  ·  vida " + MenuWidgets.Thousands(Mathf.RoundToInt(c.healthLevel1)) + "  ·  velocidade " + MenuWidgets.Num(c.moveSpeed);
            _description.text = c.description;

            MenuKit.Clear(_list);
            _rows.Clear();
            var b = c.basicAttack;
            if (b != null)
                Row("Ataque básico", b.name, MenuWidgets.BasicStats(b), b.vfx, b.vfx != null ? b.vfx.pose : null);
            if (c.abilities != null)
            {
                for (int i = 0; i < c.abilities.Length; i++)
                {
                    var a = Db.Ability(c.abilities[i]);
                    if (a == null) continue;
                    Row("Habilidade " + (i + 1), a.name, a.description + "\n<color=#98A3BA>" + MenuWidgets.AbilityStats(a) + "</color>", a.vfx,
                        a.vfx != null ? a.vfx.pose : null);
                }
            }
            var sp = Db.Ability(c.special);
            if (sp != null)
                Row("Especial · " + MenuWidgets.SpecialKind(sp) + " · nível 4", sp.name,
                    sp.description + "\n<color=#98A3BA>" + MenuWidgets.AbilityStats(sp) + "</color>", sp.vfx, sp.vfx != null ? sp.vfx.pose : null);
            if (c.passives != null)
                foreach (var p in c.passives)
                    Row("Passiva", PassiveCatalog.Name(p), PassiveCatalog.Description(p), null, null);
            _scroll.verticalNormalizedPosition = 1f;
            RefreshBuy();
        }

        private void Row(string kind, string name, string text, VfxData vfx, string pose)
        {
            var row = new AbilityRow { Pose = pose };
            row.Bg = MenuKit.Row(_list, 96, MenuKit.Alpha(MenuKit.Panel, 0.95f), name);
            row.Bg.raycastTarget = true;
            var button = row.Bg.gameObject.AddComponent<Button>();
            button.targetGraphic = row.Bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            int index = _rows.Count;
            button.onClick.AddListener(() => Select(index));
            var icon = MenuKit.Initial(row.Bg.transform, name, MenuKit.Alpha(MenuWidgets.AbilityColor(vfx, _data), vfx == null ? 0.45f : 0.9f), 64);
            MenuKit.Place((RectTransform)icon.transform.parent, Anchor.Left, 14, 0, 64, 64);
            var title = MenuKit.Label(row.Bg.transform, "<color=#98A3BA>" + kind.ToUpperInvariant() + "</color>   <b>" + name + "</b>", 17, MenuKit.Ink, TextAnchor.UpperLeft);
            MenuKit.Stretch(title, 92, 10, 14, 60);
            var body = MenuKit.Label(row.Bg.transform, text, 15, MenuKit.Ink, TextAnchor.UpperLeft);
            MenuKit.Stretch(body, 92, 36, 14, 6);
            _rows.Add(row);
        }

        private void Select(int index)
        {
            for (int i = 0; i < _rows.Count; i++)
                _rows[i].Bg.color = i == index ? MenuKit.Hex("2B3B60") : MenuKit.Alpha(MenuKit.Panel, 0.95f);
            if (index >= 0 && index < _rows.Count) _stage.PlayPose(_rows[index].Pose);
        }

        private void RefreshBuy()
        {
            var c = _data;
            bool has = AccountStore.Owns(c);
            int currency = ProfileStore.Current.Currency;
            _owned.gameObject.SetActive(has);
            _favorite.gameObject.SetActive(has);
            bool fav = AccountStore.Current.favorite == c.id;
            MenuKit.TextOf(_favorite).text = fav ? "Seu favorito" : "Definir como favorito";
            _favorite.interactable = !fav;
            _owned.text = "Você tem este campeão";
            _buy.gameObject.SetActive(!has);
            if (!has)
            {
                bool can = currency >= c.price;
                _buy.interactable = can;
                _buyText.text = can ? "COMPRAR · " + MenuWidgets.Thousands(c.price) + " " + ProfileRules.CurrencyName
                    : "Faltam " + MenuWidgets.Thousands(c.price - currency) + " " + ProfileRules.CurrencyName;
            }
            RefreshEssence();
        }

        private void Buy()
        {
            var c = _data;
            int currency = ProfileStore.Current.Currency;
            M.Confirm("Comprar " + c.name.Split(',')[0] + "?",
                "Custa " + MenuWidgets.Thousands(c.price) + " " + ProfileRules.CurrencyName + ". Você tem " + MenuWidgets.Thousands(currency) + ".",
                "Comprar", () =>
                {
                    if (ProfileStore.Buy(c.id, c.price)) M.Toast(c.name.Split(',')[0] + " liberado! Já dá para jogar com ele.");
                    RefreshBuy();
                });
        }

        private void MakeFavorite()
        {
            AccountStore.SetFavorite(_data.id);
            M.Toast(_data.name.Split(',')[0] + " aparece na tela inicial.");
            RefreshBuy();
        }
    }
}
