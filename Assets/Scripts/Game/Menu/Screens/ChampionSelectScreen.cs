using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Seleção de campeões: todos escolhem ao mesmo tempo em 30 s. Aliados à esquerda (vendo o que cada um escolhe),
    /// adversários à direita (escondidos até o carregamento), grade dos 30 no meio com filtros por classe e, ao lado, o
    /// campeão em 3D com os ícones das habilidades. Nunca dois iguais no mesmo time; na casual e na personalizada o
    /// mesmo campeão pode estar nos dois times, na ranqueada não (<see cref="ChampionPickRules"/>).
    /// </summary>
    public sealed class ChampionSelectScreen : MenuScreen
    {
        private const float AfterAllLocked = 2f;
        private static readonly string[] Filters = { "Todos", "Assassino", "Berserker", "Mago", "Mistos", "Meus" };

        private sealed class Cell
        {
            public ChampionData Data;
            public Button Button;
            public Image Bg;
            public Image Shade;
            public Text Note;
        }

        private sealed class SideRow
        {
            public Image Bg;
            public RawImage Portrait;
            public Text Name;
            public Text Pick;
        }

        private readonly List<Cell> _cells = new List<Cell>();
        private readonly List<SideRow> _allies = new List<SideRow>();
        private readonly List<SideRow> _enemies = new List<SideRow>();
        private readonly Button[] _filterButtons = new Button[6];
        private readonly Button[] _abilityIcons = new Button[4];
        private readonly Text[] _abilityLetters = new Text[4];
        private RectTransform _allyPanel, _enemyPanel;
        private CanvasGroup _gridGroup;
        private Text _timer, _name, _class, _abilityText, _confirmText;
        private Button _confirm;
        private RawImage _stageImage;
        private StageDragArea _drag;
        private ChampionStage _stage;
        private ChampionData _hover;
        private int _filter;
        private float _time;
        private float _allLockedAt = -1f;
        private float[] _botAt;
        private readonly Dictionary<int, List<string>> _botPrefs = new Dictionary<int, List<string>>();
        private readonly List<string> _playerPref = new List<string>();
        private int _shownSecond = -1;
        private bool _done;

        protected override void Build()
        {
            Background(0.94f);
            var timerBg = MenuKit.Box(Root, MenuKit.Alpha(MenuKit.Panel2, 0.95f), "Tempo", MenuKit.Pill);
            MenuKit.Place(timerBg, Anchor.Top, 0, 14, 460, 52);
            _timer = MenuKit.Label(timerBg.transform, "", 22, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Stretch(_timer, 10, 0, 10, 0);

            // Aliados e adversários
            _allyPanel = (RectTransform)MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Aliados").transform;
            MenuKit.Place(_allyPanel, Anchor.TopLeft, 16, 80, 204, 624);
            var allyTitle = MenuKit.Label(_allyPanel, "SEU TIME", 17, MenuKit.Blue, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Place(allyTitle, Anchor.Top, 0, 8, 190, 28);
            _enemyPanel = (RectTransform)MenuKit.Rounded(Root, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Adversários").transform;
            MenuKit.Place(_enemyPanel, Anchor.TopRight, 16, 80, 184, 624);
            var enemyTitle = MenuKit.Label(_enemyPanel, "ADVERSÁRIOS", 17, MenuKit.Red, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Place(enemyTitle, Anchor.Top, 0, 8, 170, 28);
            for (int i = 0; i < MatchSetup.MaxPlayersPerTeam; i++)
            {
                _allies.Add(Row(_allyPanel, i, 188));
                _enemies.Add(Row(_enemyPanel, i, 168));
            }

            // Filtros e grade
            var gridArea = MenuKit.Node(Root, "Grade");
            MenuKit.Stretch(gridArea, 232, 80, 532, 16);
            for (int i = 0; i < Filters.Length; i++)
            {
                int index = i;
                _filterButtons[i] = MenuKit.Button(gridArea, Filters[i], ButtonKind.Tab, () => SetFilter(index), 15);
                MenuKit.Place(_filterButtons[i], Anchor.TopLeft, i * 84, 0, 80, 40);
            }
            var scroll = MenuKit.Scroll(gridArea, out var content, new Vector2(92, 116), 8f, 6f);
            MenuKit.Stretch(scroll, 0, 50, 0, 0);
            _gridGroup = scroll.gameObject.AddComponent<CanvasGroup>();
            foreach (var c in Db.ChampionOrder) _cells.Add(MakeCell(content, c));

            // Detalhe do campeão
            var detail = MenuKit.Node(Root, "Detalhe");
            MenuKit.Place(detail, Anchor.TopRight, 216, 80, 300, 624);
            var frame = MenuKit.Rounded(detail, MenuKit.Stage, "Vitrine");
            MenuKit.Place(frame, Anchor.Top, 0, 0, 300, 290);
            _stageImage = MenuKit.Raw(frame.transform, null, "Campeão em 3D");
            _stageImage.raycastTarget = true;
            MenuKit.Stretch(_stageImage, 4, 4, 4, 4);
            _drag = _stageImage.gameObject.AddComponent<StageDragArea>();
            _name = MenuKit.Label(detail, "", 22, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold, "Nome");
            MenuKit.Place(_name, Anchor.Top, 0, 294, 300, 32);
            _class = MenuKit.Label(detail, "", 16, MenuKit.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, "Classe");
            MenuKit.Place(_class, Anchor.Top, 0, 324, 300, 22);
            string[] tags = { "A", "1", "2", "E" };
            for (int i = 0; i < _abilityIcons.Length; i++)
            {
                int index = i;
                _abilityIcons[i] = MenuKit.Button(detail, tags[i], ButtonKind.Normal, () => ShowAbility(index), 20);
                MenuKit.Place(_abilityIcons[i], Anchor.TopLeft, 12 + i * 72, 352, 60, 52);
                _abilityLetters[i] = MenuKit.TextOf(_abilityIcons[i]);
            }
            var textBg = MenuKit.Rounded(detail, MenuKit.Alpha(MenuKit.Panel, 0.95f), "Texto da habilidade");
            MenuKit.Place(textBg, Anchor.Top, 0, 412, 300, 128);
            _abilityText = MenuKit.Label(textBg.transform, "", 15, MenuKit.Ink, TextAnchor.UpperLeft);
            MenuKit.Stretch(_abilityText, 12, 8, 12, 8);
            _confirm = MenuKit.Button(detail, "CONFIRMAR", ButtonKind.Primary, Confirm, 26);
            MenuKit.Place(_confirm, Anchor.Bottom, 0, 0, 300, 74);
            _confirmText = MenuKit.TextOf(_confirm);
        }

        private static SideRow Row(Transform panel, int i, float width)
        {
            var r = new SideRow();
            r.Bg = MenuKit.Rounded(panel, MenuKit.Panel2, "Vaga " + i);
            MenuKit.Place(r.Bg, Anchor.Top, 0, 44 + i * 114, width, 104);
            r.Portrait = MenuWidgets.Portrait(r.Bg.transform, null);
            MenuKit.Place((RectTransform)r.Portrait.transform.parent, Anchor.Left, 8, 0, 64, 64);
            r.Name = MenuKit.Label(r.Bg.transform, "", 15, MenuKit.Ink, TextAnchor.LowerLeft, FontStyle.Bold);
            r.Name.horizontalOverflow = HorizontalWrapMode.Overflow;
            MenuKit.Place(r.Name, Anchor.TopLeft, 80, 14, width - 86, 36);
            r.Pick = MenuKit.Label(r.Bg.transform, "", 14, MenuKit.Muted, TextAnchor.UpperLeft);
            MenuKit.Place(r.Pick, Anchor.TopLeft, 80, 52, width - 86, 42);
            return r;
        }

        private Cell MakeCell(Transform content, ChampionData c)
        {
            var cell = new Cell { Data = c };
            cell.Bg = MenuKit.Rounded(content, MenuKit.Panel2, c.id);
            cell.Bg.raycastTarget = true;
            cell.Button = cell.Bg.gameObject.AddComponent<Button>();
            cell.Button.targetGraphic = cell.Bg;
            cell.Button.navigation = new Navigation { mode = Navigation.Mode.None };
            cell.Button.onClick.AddListener(() => Hover(c));
            var portrait = MenuWidgets.Portrait(cell.Bg.transform, c);
            MenuKit.Place((RectTransform)portrait.transform.parent, Anchor.Top, 0, 6, 78, 78);
            var name = MenuKit.Label(cell.Bg.transform, c.name.Split(',')[0], 13, MenuKit.Ink, TextAnchor.MiddleCenter);
            MenuKit.Place(name, Anchor.Bottom, 0, 4, 88, 26);
            cell.Shade = MenuKit.Rounded(cell.Bg.transform, MenuKit.Alpha(MenuKit.Bg, 0.72f), "Indisponível");
            MenuKit.Stretch(cell.Shade, 0, 0, 0, 0);
            cell.Note = MenuKit.Label(cell.Shade.transform, "", 13, MenuKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Stretch(cell.Note, 4, 4, 4, 30);
            return cell;
        }

        protected override void OnShow()
        {
            var pre = M.Pre;
            _done = false;
            _time = 0f;
            _allLockedAt = -1f;
            _shownSecond = -1;
            _hover = null;
            for (int i = 0; i < pre.Count; i++)
            {
                pre.SetPick(i, null);
                pre.Locked[i] = false;
            }

            // Bots escolhem em momentos diferentes, cada um com a sua ordem de preferência.
            _botAt = new float[pre.Count];
            _botPrefs.Clear();
            for (int i = 0; i < pre.Count; i++)
            {
                if (i == PreMatch.PlayerSlot) continue;
                _botAt[i] = 2f + (float)pre.Rng.NextDouble() * 12f;
                _botPrefs[i] = pre.ShuffledChampions(Db);
            }
            // Para o jogador, se o tempo acabar: o último usado, o favorito e depois os que ele tem.
            _playerPref.Clear();
            var a = AccountStore.Current;
            if (!string.IsNullOrEmpty(a.lastChampion)) _playerPref.Add(a.lastChampion);
            if (!string.IsNullOrEmpty(a.favorite)) _playerPref.Add(a.favorite);
            foreach (var c in Db.ChampionOrder) if (AccountStore.Owns(c)) _playerPref.Add(c.id);

            int per = pre.Setup.PlayersPerTeam;
            for (int i = 0; i < _allies.Count; i++)
            {
                _allies[i].Bg.gameObject.SetActive(i < per);
                _enemies[i].Bg.gameObject.SetActive(i < per);
            }
            _gridGroup.interactable = true;
            _gridGroup.alpha = 1f;
            _stage = M.Stage(0);
            _stage.AutoPoses = true;
            _stage.Acquire();
            _stageImage.texture = _stage.Texture;
            _drag.Stage = _stage;

            var start = AccountStore.Favorite(Db);
            Hover(start != null && !Blocked(start) ? start : null);
            SetFilter(0);
            RefreshSides();
        }

        protected override void OnHide()
        {
            if (_stage != null) _stage.Release();
        }

        public override bool OnBack()
        {
            M.Toast("A partida já foi aceita: escolha o campeão.");
            return true;
        }

        private bool Blocked(ChampionData c) =>
            ChampionPickRules.IsBlocked(c.id, 0, M.Pre.Picks, M.Pre.Queue, PreMatch.PlayerSlot);

        private void SetFilter(int index)
        {
            _filter = index;
            for (int i = 0; i < _filterButtons.Length; i++) MenuKit.SetKind(_filterButtons[i], i == index ? ButtonKind.TabOn : ButtonKind.Tab);
            RefreshCells();
        }

        private bool PassesFilter(ChampionData c)
        {
            switch (_filter)
            {
                case 1: return c.championClass == "Assassino" || c.secondaryClass == "Assassino";
                case 2: return c.championClass == "Berserker" || c.secondaryClass == "Berserker";
                case 3: return c.championClass == "Mago" || c.secondaryClass == "Mago";
                case 4: return !string.IsNullOrEmpty(c.secondaryClass);
                case 5: return AccountStore.Owns(c);
                default: return true;
            }
        }

        private void RefreshCells()
        {
            foreach (var cell in _cells)
            {
                var c = cell.Data;
                cell.Bg.gameObject.SetActive(PassesFilter(c));
                bool owned = AccountStore.Owns(c);
                bool blocked = Blocked(c);
                cell.Shade.gameObject.SetActive(!owned || blocked);
                cell.Note.text = !owned ? "Comprar\nna loja" : "Já\nescolhido";
                cell.Bg.color = _hover == c ? MenuKit.Gold : MenuKit.Panel2;
            }
        }

        private void Hover(ChampionData c)
        {
            var pre = M.Pre;
            if (c != null && pre.Locked[PreMatch.PlayerSlot]) return;
            if (c != null && (!AccountStore.Owns(c) || Blocked(c)))
            {
                // Dá para ver o campeão, mas não escolher.
                ShowChampion(c);
                M.Toast(!AccountStore.Owns(c) ? c.name.Split(',')[0] + " ainda não foi comprado." : "Já escolhido por outro jogador.");
                return;
            }
            _hover = c;
            pre.SetPick(PreMatch.PlayerSlot, c != null ? c.id : null);
            ShowChampion(c);
            RefreshCells();
            RefreshSides();
        }

        private ChampionData _shown;

        private void ShowChampion(ChampionData c)
        {
            _shown = c;
            _stage.Show(c);
            _name.text = c != null ? c.name : "Escolha um campeão";
            _class.text = c != null ? "<color=#" + ColorUtility.ToHtmlStringRGB(MenuKit.ClassColor(c.championClass)) + ">" +
                                      MenuKit.ClassLabel(c) + "</color>  ·  vida " + MenuWidgets.Thousands(Mathf.RoundToInt(c.healthLevel1)) : "";
            for (int i = 0; i < _abilityIcons.Length; i++)
            {
                _abilityIcons[i].gameObject.SetActive(c != null);
                if (c == null) continue;
                var vfx = i == 0 ? c.basicAttack != null ? c.basicAttack.vfx : null : AbilityAt(c, i) != null ? AbilityAt(c, i).vfx : null;
                ((Image)_abilityIcons[i].targetGraphic).color = MenuKit.Alpha(MenuWidgets.AbilityColor(vfx, c), 0.85f);
            }
            if (c != null) ShowAbility(0);
            else _abilityText.text = "";
        }

        private AbilityData AbilityAt(ChampionData c, int index)
        {
            if (index == 3) return Db.Ability(c.special);
            int a = index - 1;
            return c.abilities != null && a >= 0 && a < c.abilities.Length ? Db.Ability(c.abilities[a]) : null;
        }

        private void ShowAbility(int index)
        {
            var c = _shown;
            if (c == null) return;
            if (index == 0)
            {
                var b = c.basicAttack;
                _abilityText.text = "<b>Ataque básico · " + (b != null ? b.name : "") + "</b>\n" + MenuWidgets.BasicStats(b) +
                                    "\n<color=#98A3BA>Passivas: " + PassiveNames(c) + "</color>";
                if (b != null && b.vfx != null) _stage.PlayPose(b.vfx.pose);
                return;
            }
            var a = AbilityAt(c, index);
            if (a == null)
            {
                _abilityText.text = "";
                return;
            }
            string label = index == 3 ? "Especial (nível 4, " + MenuWidgets.SpecialKind(a) + ")" : "Hab " + index;
            _abilityText.text = "<b>" + label + " · " + a.name + "</b>\n" + a.description + "\n<color=#98A3BA>" + MenuWidgets.AbilityStats(a) + "</color>";
            if (a.vfx != null) _stage.PlayPose(a.vfx.pose);
        }

        private static string PassiveNames(ChampionData c)
        {
            if (c.passives == null || c.passives.Length == 0) return "nenhuma";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < c.passives.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(PassiveCatalog.Name(c.passives[i]));
            }
            return sb.ToString();
        }

        private void Confirm()
        {
            var pre = M.Pre;
            if (pre.Locked[PreMatch.PlayerSlot]) return;
            if (_hover == null)
            {
                M.Toast("Escolha um campeão primeiro.");
                return;
            }
            pre.Locked[PreMatch.PlayerSlot] = true;
            _gridGroup.interactable = false;
            _gridGroup.alpha = 0.55f;
            RefreshSides();
        }

        private void RefreshSides()
        {
            var pre = M.Pre;
            int per = pre.Setup.PlayersPerTeam;
            for (int slot = 0; slot < pre.Count; slot++)
            {
                int team = pre.TeamOf(slot);
                int i = team == 0 ? slot : slot - per;
                var row = team == 0 ? _allies[i] : _enemies[i];
                row.Name.text = pre.Names[slot];
                Db.Champions.TryGetValue(pre.Picks[slot].ChampionId ?? "", out var pick);
                if (team == 0)
                {
                    row.Portrait.texture = pick != null ? ChampionPortraits.Get(pick) : null;
                    row.Portrait.enabled = pick != null;
                    row.Pick.text = pick == null ? "escolhendo" :
                        pick.name.Split(',')[0] + (pre.Locked[slot] ? "\n<color=#5CCB8A>pronto</color>" : "");
                    row.Bg.color = slot == PreMatch.PlayerSlot ? MenuKit.Hex("26365A") : MenuKit.Panel2;
                }
                else
                {
                    // Adversários ficam escondidos até o carregamento; só aparece se já confirmou.
                    row.Portrait.texture = null;
                    row.Portrait.enabled = false;
                    row.Pick.text = pre.Locked[slot] ? "<color=#5CCB8A>pronto</color>" : "escolhendo";
                }
            }
            bool locked = pre.Locked[PreMatch.PlayerSlot];
            _confirmText.text = locked ? "CONFIRMADO" : "CONFIRMAR";
            MenuKit.SetKind(_confirm, locked ? ButtonKind.TabOn : ButtonKind.Primary);
        }

        public override void Tick(float dt)
        {
            if (_done) return;
            var pre = M.Pre;
            _time += dt;
            bool changed = false;
            for (int slot = 0; slot < pre.Count; slot++)
            {
                if (slot == PreMatch.PlayerSlot || pre.Locked[slot] || _time < _botAt[slot]) continue;
                string id = ChampionPickRules.AutoPick(_botPrefs[slot], pre.TeamOf(slot), pre.Picks, pre.Queue, slot);
                pre.SetPick(slot, id);
                pre.Locked[slot] = true;
                changed = true;
            }
            if (changed)
            {
                RefreshSides();
                RefreshCells();
            }

            float left = ChampionPickRules.PickSeconds - _time;
            if (_allLockedAt < 0f)
            {
                int second = Mathf.CeilToInt(left);
                if (second != _shownSecond)
                {
                    _shownSecond = second;
                    _timer.text = Clock(left) + "  ·  " + (pre.Locked[PreMatch.PlayerSlot] ? "Aguardando os outros" : "Escolha seu campeão");
                }
                if (left <= 0f) ForceRemaining();
                if (AllLocked())
                {
                    _allLockedAt = _time;
                    _timer.text = "Todos prontos!";
                }
            }
            else if (_time - _allLockedAt >= AfterAllLocked)
            {
                _done = true;
                M.Replace<LoadingScreen>();
            }
        }

        private bool AllLocked()
        {
            var pre = M.Pre;
            for (int i = 0; i < pre.Count; i++) if (!pre.Locked[i]) return false;
            return true;
        }

        /// <summary>O tempo acabou: quem não confirmou fica com a escolha atual ou com uma automática.</summary>
        private void ForceRemaining()
        {
            var pre = M.Pre;
            if (!pre.Locked[PreMatch.PlayerSlot])
            {
                string id = pre.Picks[PreMatch.PlayerSlot].ChampionId;
                if (string.IsNullOrEmpty(id)) id = ChampionPickRules.AutoPick(_playerPref, 0, pre.Picks, pre.Queue, PreMatch.PlayerSlot);
                pre.SetPick(PreMatch.PlayerSlot, id);
                pre.Locked[PreMatch.PlayerSlot] = true;
                if (id != null && Db.Champions.TryGetValue(id, out var c)) ShowChampion(c);
            }
            for (int slot = 0; slot < pre.Count; slot++)
            {
                if (pre.Locked[slot]) continue;
                pre.SetPick(slot, ChampionPickRules.AutoPick(_botPrefs[slot], pre.TeamOf(slot), pre.Picks, pre.Queue, slot));
                pre.Locked[slot] = true;
            }
            _gridGroup.interactable = false;
            RefreshSides();
        }
    }
}
