using Arena.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Arena.Game
{
    /// <summary>
    /// Interface simples do protótipo em IMGUI: placar, vida, gold, botões, inventário e painel da loja.
    /// A interface final fica para depois do protótipo (GDD, Perguntas abertas: Interface).
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        public Champion Player;
        public PlayerControls Controls;

        private Vector2 _shopScroll;
        private ItemDefinition _selected;
        private OwnedItem _inspected;
        private GUIStyle _label, _center, _small, _button;
        private Texture2D _white;

        private float S => Screen.height / 720f;

        private void EnsureStyles()
        {
            if (_label != null) return;
            _white = Texture2D.whiteTexture;
            _label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(20 * S), fontStyle = FontStyle.Bold };
            _label.normal.textColor = Color.white;
            _center = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter };
            _small = new GUIStyle(_label) { fontSize = Mathf.RoundToInt(15 * S), fontStyle = FontStyle.Normal, wordWrap = true };
            _button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(16 * S), wordWrap = true };
            _gold = new GUIStyle(_label) { alignment = TextAnchor.MiddleRight };
            _gold.normal.textColor = new Color(1f, 0.85f, 0.35f);
            _hpText = new GUIStyle(_center) { fontSize = Mathf.RoundToInt(15 * S) };
            _chipTag = new GUIStyle(_center) { fontSize = Mathf.RoundToInt(11 * S) };
            _chipTag.normal.textColor = new Color(0.08f, 0.08f, 0.1f);
            _chipValue = new GUIStyle(_label) { fontSize = Mathf.RoundToInt(17 * S), alignment = TextAnchor.MiddleLeft };
            _gain = new GUIStyle(_small) { richText = true };
            _tabLevel = new GUIStyle(_small) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(11 * S) };
            _tabStatsStyle = new GUIStyle(_small) { fontSize = Mathf.RoundToInt(12 * S) };
        }

        private GUIStyle _tabLevel, _tabStatsStyle;

        private GUIStyle _gold, _hpText, _chipTag, _chipValue, _gain;

        private void OnGUI()
        {
            var match = MatchManager.Instance;
            if (Player == null || match == null || match.State == null) return;
            EnsureStyles();
            PlayerControls.BlockedRect = Rect.zero;

            HandleTabKey();
            DrawTop(match);
            DrawSeatBanner(match);
            DrawPlayerPanel();
            DrawFeed(match);
            if (match.State.Phase == MatchPhase.Ended)
            {
                DrawEnd(match);
                return;
            }
            if (Player.IsDead)
            {
                GUI.Label(new Rect(0, Screen.height * 0.4f, Screen.width, 60 * S),
                    "Renascendo em " + Player.RespawnTimeLeft.ToString("0.0") + " s", _center);
            }
            DrawJoystick();
            DrawButtons();
            DrawInventory();
            DrawShop(match);
            if (_tabOpen) DrawScoreboard(match);
        }

        private void DrawTop(MatchManager match)
        {
            var st = match.State;
            string clock = st.Phase == MatchPhase.SuddenDeath
                ? "MORTE SÚBITA " + Mathf.CeilToInt(st.Rules.SuddenDeathSeconds - st.SuddenDeathElapsed)
                : Format(st.TimeLeft);
            Box(new Rect(Screen.width / 2f - 170 * S, 8 * S, 340 * S, 58 * S), new Color(0, 0, 0, 0.5f));
            GUI.Label(new Rect(Screen.width / 2f - 170 * S, 8 * S, 340 * S, 30 * S),
                "<color=#66B3FF>" + st.Kills(0) + "</color>   " + clock + "   <color=#FF6666>" + st.Kills(1) + "</color>",
                new GUIStyle(_center) { richText = true });
            GUI.Label(new Rect(Screen.width / 2f - 170 * S, 36 * S, 340 * S, 26 * S),
                match.ModeLabel + "  ·  meta " + st.Rules.KillTarget + " abates  ·  gold x" + GoldRules.Multiplier(st.Elapsed).ToString("0.0") + "  ·  toque: placar", new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter });
            // Tocar no placar abre e fecha o placar completo (tab).
            if (st.Phase != MatchPhase.Ended && GUI.Button(new Rect(Screen.width / 2f - 170 * S, 8 * S, 340 * S, 58 * S), GUIContent.none, GUIStyle.none))
                _tabOpen = !_tabOpen;
        }

        /// <summary>Aviso de queda do jogador deste aparelho: prazo para voltar ou bot jogando no lugar.</summary>
        private void DrawSeatBanner(MatchManager match)
        {
            var seat = match.LocalSeat;
            if (seat == null || seat.Rule.Control == SeatControl.Jogador) return;
            string text = seat.Rule.Control == SeatControl.Desconectado
                ? "Você caiu. Um bot entra no seu lugar em " + Mathf.CeilToInt(seat.Rule.SecondsUntilBot) + " s  (F9 para voltar)"
                : "Um bot está jogando no seu lugar  (F9 para voltar e assumir o personagem dele)";
            var r = new Rect(Screen.width / 2f - 260 * S, 72 * S, 520 * S, 30 * S);
            Box(r, new Color(0.6f, 0.1f, 0.1f, 0.75f));
            GUI.Label(r, text, new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter });
        }

        // ---------- placar completo (tab) ----------

        private bool _tabOpen;
        private float _tabTimer;
        private readonly System.Collections.Generic.Dictionary<Champion, string> _tabLine = new System.Collections.Generic.Dictionary<Champion, string>();
        private readonly System.Collections.Generic.Dictionary<Champion, string> _tabStats = new System.Collections.Generic.Dictionary<Champion, string>();
        private readonly System.Collections.Generic.List<Champion> _tabOrder = new System.Collections.Generic.List<Champion>();
        private static readonly StatType[] AllStats = (StatType[])System.Enum.GetValues(typeof(StatType));

        /// <summary>Tab no teclado abre e fecha o placar completo (evento do IMGUI: funciona com os dois sistemas de entrada).</summary>
        private void HandleTabKey()
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Tab)
            {
                _tabOpen = !_tabOpen;
                e.Use();
            }
            // Teste da regra de queda (sem online ainda): F9 simula cair da partida e voltar.
            else if (e.type == EventType.KeyDown && e.keyCode == KeyCode.F9 && MatchManager.Instance != null)
            {
                var match = MatchManager.Instance;
                var seat = match.LocalSeat;
                if (seat != null)
                {
                    if (seat.Rule.Control == SeatControl.Jogador) match.Disconnect(seat);
                    else match.Reconnect(seat);
                }
                e.Use();
            }
        }

        /// <summary>Textos do placar montados 4 vezes por segundo (chamado do Update), não a cada OnGUI.</summary>
        private void RefreshScoreboard(MatchManager match)
        {
            _tabTimer -= Time.unscaledDeltaTime;
            if (_tabTimer > 0f && _tabOrder.Count > 0) return;
            _tabTimer = 0.25f;
            _tabOrder.Clear();
            // Você primeiro, depois seus aliados e por fim os inimigos.
            _tabOrder.Add(Player);
            foreach (var c in match.Champions) if (c != Player && c.Team == Player.Team) _tabOrder.Add(c);
            foreach (var c in match.Champions) if (c.Team != Player.Team) _tabOrder.Add(c);

            var sb = new System.Text.StringBuilder();
            foreach (var c in _tabOrder)
            {
                // Pede o retrato aqui (Update), não no OnGUI: a primeira vez monta o modelo e a câmera.
                ChampionPortraits.Get(c.Data);
                string nick = string.IsNullOrEmpty(c.Nickname) ? "" : c.Nickname + (c == Player ? " (você)" : "") + "  ·  ";
                string name = nick + c.Data.name.Split(',')[0];
                _tabLine[c] = name + "   nv " + c.Level + "   " + c.Kills + " / " + c.Deaths + " / " + c.AssistCount +
                              "   dano " + Mathf.RoundToInt(c.DamageDealtToHeroes) + (c.IsDead ? "   (morto)" : "");
                // Atributos vindos dos itens (já com os tetos do GDD aplicados).
                sb.Length = 0;
                foreach (var stat in AllStats)
                {
                    float v = c.Stats.Get(stat);
                    if (v <= 0f) continue;
                    if (sb.Length > 0) sb.Append("  ·  ");
                    sb.Append(ItemText.StatName(stat)).Append(' ').Append(ItemText.FormatValue(stat, v));
                }
                _tabStats[c] = sb.Length > 0 ? sb.ToString() : "Sem atributos de itens ainda.";
            }
        }

        /// <summary>
        /// Placar completo: para cada jogador, nível, A/M/A (abates, mortes, assistências), dano em heróis, itens e os
        /// atributos que os itens dão. Seu time em azul, inimigos em vermelho.
        /// </summary>
        private void DrawScoreboard(MatchManager match)
        {
            float w = Mathf.Min(Screen.width - 40 * S, 900 * S);
            float headerH = 40 * S, teamH = 26 * S;
            // Até 10 jogadores (5x5): as linhas encolhem para o placar caber na tela.
            float room = Screen.height - 84 * S - headerH - 2 * teamH - 16 * S;
            float rowH = Mathf.Min(74 * S, room / Mathf.Max(1, _tabOrder.Count));
            float h = headerH + 2 * teamH + _tabOrder.Count * rowH + 16 * S;
            var rect = new Rect(Screen.width / 2f - w / 2f, 74 * S, w, h);
            PlayerControls.BlockedRect = rect;
            Box(rect, new Color(0.03f, 0.03f, 0.07f, 0.92f));
            GUI.Label(new Rect(rect.x + 14 * S, rect.y + 6 * S, w, 30 * S), "Placar   ·   A/M/A = abates / mortes / assistências", _label);
            if (GUI.Button(new Rect(rect.xMax - 44 * S, rect.y + 6 * S, 36 * S, 30 * S), "X", _button)) _tabOpen = false;

            float y = rect.y + headerH;
            float tile = Mathf.Clamp(rowH - 40 * S, 14 * S, 30 * S), gap = 4 * S;
            var st = match.State;
            int lastTeam = -1;
            foreach (var c in _tabOrder)
            {
                if (!_tabLine.TryGetValue(c, out var line)) continue;
                bool ally = c.Team == Player.Team;
                // Cabeçalho de cada time com o total de abates (o que conta para a vitória).
                if (c.Team != lastTeam)
                {
                    lastTeam = c.Team;
                    string side = c.Team == 0 ? "azul" : "vermelho";
                    string head = (ally ? "Seu time" : "Inimigos") + " (" + side + ")  ·  " + st.Kills(c.Team) + " / " + st.Rules.KillTarget + " abates";
                    GUI.Label(new Rect(rect.x + 14 * S, y, w - 28 * S, teamH),
                        "<color=" + (c.Team == 0 ? "#66B3FF" : "#FF6666") + ">" + head + "</color>", new GUIStyle(_small) { richText = true });
                    y += teamH;
                }
                var row = new Rect(rect.x + 8 * S, y, w - 16 * S, rowH - 6 * S);
                Box(row, c == Player ? new Color(1f, 1f, 1f, 0.10f) : new Color(1f, 1f, 1f, 0.04f));
                Box(new Rect(row.x, row.y, 5 * S, row.height), ally ? new Color(0.4f, 0.7f, 1f) : new Color(1f, 0.4f, 0.4f));
                // Rosto do campeão (filmado do modelo 3D) com moldura na cor do time.
                float face = row.height - 8 * S;
                var faceRect = new Rect(row.x + 12 * S, row.y + 4 * S, face, face);
                Box(new Rect(faceRect.x - 2 * S, faceRect.y - 2 * S, face + 4 * S, face + 4 * S), ally ? new Color(0.4f, 0.7f, 1f) : new Color(1f, 0.4f, 0.4f));
                var portrait = ChampionPortraits.Get(c.Data);
                if (portrait != null) GUI.DrawTexture(faceRect, portrait, ScaleMode.ScaleAndCrop);
                if (c.IsDead) Box(faceRect, new Color(0f, 0f, 0f, 0.55f));
                float left = faceRect.xMax + 10 * S;
                GUI.Label(new Rect(left, row.y + 2 * S, row.xMax - left - 6 * S, 26 * S), line, _small);

                // Itens: ícones na ordem do inventário.
                float ix = left, iy = row.y + 28 * S;
                var items = c.Inventory.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    var r = new Rect(ix + i * (tile + gap), iy, tile, tile);
                    GUI.DrawTexture(r, ItemIcons.Get(items[i].Definition));
                    if (items[i].Level > 1)
                        GUI.Label(new Rect(r.x, r.yMax - 14 * S, r.width - 2 * S, 14 * S), "+" + (items[i].Level - 1), _tabLevel);
                }
                float statsX = ix + 7 * (tile + gap) + 8 * S;
                GUI.Label(new Rect(statsX, iy - 2 * S, row.xMax - statsX - 6 * S, tile + 6 * S), _tabStats[c], _tabStatsStyle);
                y += rowH;
            }
        }

        // ---------- painel do jogador: vida, nível, gold e atributos ----------

        /// <summary>Atributos do painel: cor, sigla, nome e como ler o valor do campeão.</summary>
        private struct StatChipDef
        {
            public Color Color;
            public string Tag, Name;
            public System.Func<Champion, string> Value;
        }

        private static readonly StatChipDef[] MainStats =
        {
            new StatChipDef { Color = new Color(0.95f, 0.45f, 0.2f), Tag = "DN", Name = "Dano do ataque", Value = c => Mathf.RoundToInt(c.BasicDamage).ToString() },
            new StatChipDef { Color = new Color(0.65f, 0.4f, 1f), Tag = "PM", Name = "Poder mágico", Value = c => Mathf.RoundToInt(c.Stats.Get(StatType.MagicPower)).ToString() },
            new StatChipDef { Color = new Color(1f, 0.85f, 0.3f), Tag = "CR", Name = "Crítico", Value = c => Pct(c.Stats.Get(StatType.CritChance)) },
            new StatChipDef { Color = new Color(0.6f, 0.7f, 0.85f), Tag = "AF", Name = "Armadura física", Value = c => Pct(c.Stats.Get(StatType.PhysicalArmor)) },
            new StatChipDef { Color = new Color(0.35f, 0.85f, 0.85f), Tag = "AM", Name = "Armadura mágica", Value = c => Pct(c.Stats.Get(StatType.MagicArmor)) },
            new StatChipDef { Color = new Color(0.5f, 0.9f, 0.45f), Tag = "VL", Name = "Velocidade", Value = c => c.MoveSpeed.ToString("0.0") },
        };

        private static readonly StatType[] ExtraStats =
        {
            StatType.AttackSpeed, StatType.PhysicalPenetration, StatType.MagicPenetration, StatType.Lifesteal,
            StatType.Bleed, StatType.AntiHeal, StatType.AntiCrit, StatType.AntiBleed, StatType.MaxHealthDamage,
            StatType.SlowOnHit, StatType.AbilityDamage, StatType.SpecialDamage,
        };

        private static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";

        // Textos do painel montados 4 vezes por segundo, fora do OnGUI (que roda várias vezes por quadro).
        private readonly string[] _statValues = new string[6];
        private string _healthText, _levelText, _goldText, _extraText;
        private float _textTimer, _healthTrail = -1f;
        private bool _statsExpanded;

        private void Update()
        {
            if (Player == null || Player.Data == null) return;
            ChampionPortraits.Tick();
            if (_tabOpen && MatchManager.Instance != null) RefreshScoreboard(MatchManager.Instance);
            // A faixa branca atrás da vida mostra o dano que acabou de entrar e desce devagar.
            float hp = Player.MaxHealth > 0f ? Player.Health / Player.MaxHealth : 0f;
            _healthTrail = _healthTrail < 0f || hp > _healthTrail ? hp : Mathf.MoveTowards(_healthTrail, hp, Time.deltaTime * 0.6f);

            _textTimer -= Time.unscaledDeltaTime;
            if (_textTimer > 0f && _healthText != null) return;
            _textTimer = 0.25f;
            for (int i = 0; i < MainStats.Length; i++) _statValues[i] = MainStats[i].Value(Player);
            _healthText = Mathf.CeilToInt(Player.Health) + " / " + Mathf.CeilToInt(Player.MaxHealth) +
                          (Player.Shield > 0 ? "   +" + Mathf.CeilToInt(Player.Shield) + " escudo" : "");
            _levelText = Player.Data.name.Split(',')[0] + "  ·  nível " + Player.Level +
                         (Player.Status.Invisible ? "  ·  invisível" : "") + (Player.Status.SpawnProtected ? "  ·  protegido" : "");
            _goldText = Player.Wallet.Gold + " gold";
            var sb = new System.Text.StringBuilder();
            foreach (var s in ExtraStats)
            {
                float v = Player.Stats.Get(s);
                if (v <= 0f) continue;
                sb.Append(ItemText.StatName(s)).Append(' ').Append(ItemText.FormatValue(s, v)).Append('\n');
            }
            _extraText = sb.Length > 0 ? sb.ToString().TrimEnd('\n') : "Sem outros atributos de itens ainda.";
        }

        private void DrawPlayerPanel()
        {
            if (_healthText == null) Update();
            float x = 12 * S, y = 10 * S, w = 320 * S;
            float chipH = 30 * S, chipGap = 5 * S;
            float panelH = 34 * S + 30 * S + 16 * S + 2 * chipH + chipGap + 14 * S;
            Box(new Rect(x - 6 * S, y - 4 * S, w + 12 * S, panelH), new Color(0, 0, 0, 0.55f));

            // Nome, nível e gold na mesma linha.
            GUI.Label(new Rect(x, y, w, 28 * S), _levelText, _label);
            GUI.Label(new Rect(x, y, w, 28 * S), _goldText, _gold);
            y += 32 * S;

            DrawHealthBar(new Rect(x, y, w, 26 * S));
            y += 30 * S;

            // Experiência: barra fina até o próximo nível.
            float xpFrac = Player.Xp.XpNeededThisLevel > 0 ? (float)Player.Xp.XpIntoLevel / Player.Xp.XpNeededThisLevel : 1f;
            Bar(new Rect(x, y, w, 8 * S), xpFrac, new Color(0.6f, 0.4f, 1f), null);
            y += 16 * S;

            // Atributos em 2 linhas de 3, com cor e sigla. Tocar abre a lista completa.
            float cw = (w - 2 * chipGap) / 3f;
            var area = new Rect(x, y, w, 2 * chipH + chipGap);
            for (int i = 0; i < MainStats.Length; i++)
            {
                var r = new Rect(x + (i % 3) * (cw + chipGap), y + (i / 3) * (chipH + chipGap), cw, chipH);
                StatChip(r, MainStats[i].Color, MainStats[i].Tag, _statValues[i]);
            }
            if (GUI.Button(area, GUIContent.none, GUIStyle.none)) _statsExpanded = !_statsExpanded;
            if (_statsExpanded)
            {
                float lh = _small.CalcHeight(new GUIContent(_extraText), w - 16 * S);
                var box = new Rect(x - 6 * S, area.yMax + 10 * S, w + 12 * S, lh + 40 * S);
                Box(box, new Color(0.05f, 0.05f, 0.1f, 0.9f));
                GUI.Label(new Rect(x, box.y + 4 * S, w, 24 * S), "Atributos  (toque de novo para fechar)", _small);
                GUI.Label(new Rect(x + 8 * S, box.y + 28 * S, w - 16 * S, lh), _extraText, _small);
            }
        }

        private float PanelBottom => 10 * S + 34 * S + 30 * S + 16 * S + 2 * 30 * S + 5 * S + 14 * S;

        /// <summary>Vida com cor pela porcentagem, marcas a cada 100 de vida, dano recente em branco e escudo em azul.</summary>
        private void DrawHealthBar(Rect r)
        {
            float max = Mathf.Max(1f, Player.MaxHealth);
            float hp = Mathf.Clamp01(Player.Health / max);
            float shield = Mathf.Clamp01(Player.Shield / max);
            Box(r, new Color(0.1f, 0.1f, 0.12f, 0.9f));
            if (_healthTrail > hp) Box(new Rect(r.x, r.y, r.width * _healthTrail, r.height), new Color(1f, 1f, 1f, 0.55f));
            Color color = hp > 0.5f ? new Color(0.25f, 0.8f, 0.3f) : hp > 0.25f ? new Color(0.95f, 0.75f, 0.2f) : new Color(0.9f, 0.25f, 0.2f);
            Box(new Rect(r.x, r.y, r.width * hp, r.height), color);
            if (shield > 0f)
            {
                float sx = Mathf.Min(r.xMax, r.x + r.width * hp);
                float sw = Mathf.Min(r.xMax - sx, r.width * shield);
                Box(new Rect(sx, r.y, sw, r.height), new Color(0.55f, 0.8f, 1f, 0.85f));
            }
            // Marcas: fina a cada 100 de vida, grossa a cada 1000 (com muita vida, só as de 1000).
            bool fine = max / 100f <= 40f;
            for (int v = 100; v < max; v += 100)
            {
                bool big = v % 1000 == 0;
                if (!big && !fine) continue;
                float tx = r.x + r.width * (v / max);
                Box(new Rect(tx, r.y, big ? 2f * S : 1f, big ? r.height : r.height * 0.45f), new Color(0f, 0f, 0f, big ? 0.6f : 0.4f));
            }
            GUI.Label(r, _healthText, _hpText);
        }

        private void StatChip(Rect r, Color color, string tag, string value)
        {
            Box(r, new Color(0f, 0f, 0f, 0.35f));
            var badge = new Rect(r.x + 3 * S, r.y + 3 * S, r.height - 6 * S, r.height - 6 * S);
            Box(badge, color);
            GUI.Label(badge, tag, _chipTag);
            GUI.Label(new Rect(badge.xMax + 5 * S, r.y, r.xMax - badge.xMax - 6 * S, r.height), value, _chipValue);
        }

        private void DrawFeed(MatchManager match)
        {
            float y = PanelBottom + (_statsExpanded ? 150 * S : 8 * S);
            foreach (var line in match.Feed)
            {
                GUI.Label(new Rect(12 * S, y, 420 * S, 24 * S), line, _small);
                y += 22 * S;
            }
        }

        private void DrawJoystick()
        {
            if (Controls == null || !Controls.JoystickActive) return;
            Vector2 o = Gui(Controls.JoystickOrigin);
            Vector2 c = Gui(Controls.JoystickCurrent);
            float r = Controls.JoystickRadius;
            Circle(o, r, new Color(1, 1, 1, 0.15f));
            Vector2 knob = o + Vector2.ClampMagnitude(c - o, r);
            Circle(knob, r * 0.45f, new Color(1, 1, 1, 0.45f));
        }

        private void DrawButtons()
        {
            if (Controls == null) return;
            foreach (var b in Controls.Buttons)
            {
                Vector2 center = Gui(b.Center);
                string label;
                float cooldown = 0f;
                bool locked = false;
                switch (b.Id)
                {
                    case PlayerControls.Button.Attack:
                        label = Player.Data.basicAttack.name + "\n(J)";
                        break;
                    case PlayerControls.Button.Ability1:
                    case PlayerControls.Button.Ability2:
                    case PlayerControls.Button.Special:
                        int slot = b.Id == PlayerControls.Button.Ability1 ? 0 : b.Id == PlayerControls.Button.Ability2 ? 1 : 2;
                        var a = Player.Abilities[slot];
                        label = (a != null ? a.name : "-") + "\n(" + (slot == 0 ? "K" : slot == 1 ? "L" : "Espaço") + ")";
                        cooldown = Player.CooldownLeft[slot];
                        locked = slot == Champion.SlotSpecial && !Player.SpecialUnlocked;
                        if (locked) label = "Especial\nnível 4";
                        break;
                    case PlayerControls.Button.Interact:
                        label = "Abrir baú\n(E)";
                        break;
                    default:
                        label = "Frasco " + Player.Inventory.Consumables + "\n(Q)";
                        break;
                }
                Color bg = locked ? new Color(0.2f, 0.2f, 0.2f, 0.5f)
                    : cooldown > 0f ? new Color(0.3f, 0.3f, 0.3f, 0.6f)
                    : b.Id == PlayerControls.Button.Special ? new Color(1f, 0.5f, 0.1f, 0.6f)
                    : b.Id == PlayerControls.Button.Interact ? new Color(0.9f, 0.7f, 0.2f, 0.6f) : new Color(1, 1, 1, 0.25f);
                Circle(center, b.Radius, bg);
                var rect = new Rect(center.x - b.Radius, center.y - b.Radius, b.Radius * 2f, b.Radius * 2f);
                GUI.Label(rect, cooldown > 0f ? Mathf.CeilToInt(cooldown).ToString() : label,
                    cooldown > 0f ? _center : new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter });
            }
        }

        private static readonly SlotType[] SlotOrder =
        {
            SlotType.Normal, SlotType.Normal, SlotType.Normal, SlotType.Movimentacao,
            SlotType.Equipamento, SlotType.Raro, SlotType.Raro,
        };

        /// <summary>Inventário com os 7 espaços em ícones. Tocar num item mostra os atributos dele ao lado.</summary>
        private void DrawInventory()
        {
            float tile = 50 * S, gap = 6 * S;
            float w = 4 * tile + 3 * gap, x = Screen.width - w - 12 * S, y = 10 * S;
            Box(new Rect(x - 6 * S, y - 4 * S, w + 12 * S, 30 * S + 2 * tile + gap + 8 * S), new Color(0, 0, 0, 0.5f));
            GUI.Label(new Rect(x, y, w, 24 * S), "Itens", _label);
            y += 28 * S;

            var used = new System.Collections.Generic.List<OwnedItem>();
            for (int i = 0; i < SlotOrder.Length; i++)
            {
                var r = new Rect(x + (i % 4) * (tile + gap), y + (i / 4) * (tile + gap), tile, tile);
                OwnedItem owned = null;
                foreach (var it in Player.Inventory.Items)
                {
                    if (it.Definition.Slot == SlotOrder[i] && !used.Contains(it))
                    {
                        owned = it;
                        used.Add(it);
                        break;
                    }
                }
                if (owned == null)
                {
                    Box(r, new Color(1, 1, 1, 0.08f));
                    GUI.Label(r, SlotShort(SlotOrder[i]), new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(11 * S) });
                    continue;
                }
                bool selected = _inspected == owned;
                if (selected) Box(new Rect(r.x - 2 * S, r.y - 2 * S, r.width + 4 * S, r.height + 4 * S), new Color(1f, 0.9f, 0.4f, 0.9f));
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) _inspected = selected ? null : owned;
                GUI.DrawTexture(r, ItemIcons.Get(owned.Definition));
                if (owned.Level > 1)
                    GUI.Label(new Rect(r.x, r.yMax - 18 * S, r.width - 3 * S, 18 * S), "+" + (owned.Level - 1),
                        new GUIStyle(_small) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold });
            }

            // Painel de detalhes ao lado do inventário (fecha ao morrer).
            if (Player.IsDead) _inspected = null;
            if (_inspected != null && !IsOwned(Player.Inventory.Items, _inspected)) _inspected = null;
            static bool IsOwned(System.Collections.Generic.IReadOnlyList<OwnedItem> list, OwnedItem item)
            {
                for (int i = 0; i < list.Count; i++) if (list[i] == item) return true;
                return false;
            }
            if (_inspected != null && (Controls == null || Controls.OpenShop == null))
            {
                float dw = 300 * S;
                var detail = new Rect(x - dw - 16 * S, 75 * S, dw, 300 * S);
                Box(detail, new Color(0.05f, 0.05f, 0.1f, 0.9f));
                DrawItemDetails(new Rect(detail.x + 10 * S, detail.y + 10 * S, detail.width - 20 * S, detail.height - 20 * S),
                    _inspected.Definition, _inspected, null);
            }
        }

        /// <summary>Loja do baú: grade de ícones à esquerda e, ao tocar num item, os atributos dele à direita.</summary>
        private void DrawShop(MatchManager match)
        {
            var shop = Controls != null ? Controls.OpenShop : null;
            if (shop == null)
            {
                _selected = null;
                _shopTab = ShopTab.Geral; // ao abrir de novo, começa pela aba principal
                return;
            }
            float w = 820 * S, h = 500 * S;
            var rect = new Rect(Screen.width / 2f - w / 2f, 70 * S, w, h);
            PlayerControls.BlockedRect = rect;
            Box(rect, new Color(0.05f, 0.05f, 0.1f, 0.9f));
            GUI.Label(new Rect(rect.x + 12 * S, rect.y + 8 * S, w, 26 * S),
                (shop.Kind == ShopKind.Mitica ? "Baú mítico" : "Baú") + "  ·  gold " + Player.Wallet.Gold, _label);
            if (GUI.Button(new Rect(rect.xMax - 110 * S, rect.y + 8 * S, 100 * S, 30 * S), "Fechar", _button))
                Controls.CloseShop();

            float y = rect.y + 42 * S;
            float gridWidth = 450 * S;
            var order = shop.ActiveOrderOf(Player);
            if (order != null)
            {
                Bar(new Rect(rect.x + 12 * S, y, w - 24 * S, 18 * S), order.Progress, new Color(1f, 0.8f, 0.2f),
                    "Entregando " + order.Item.Name + " (morrer agora deixa o item no baú)");
                y += 24 * S;
            }
            foreach (var o in shop.Orders)
            {
                if (o.State != PurchaseState.Claimable) continue;
                bool usable = Player.Inventory.ClassAllows(o.Item);
                string blocked = usable ? WhyCannotClaim(shop, o) : null;
                GUI.enabled = blocked == null;
                if (GUI.Button(new Rect(rect.x + 12 * S, y, gridWidth, 28 * S),
                        (usable ? "Resgatar " : "Destruir ") + o.Item.Name + " (" + Mathf.CeilToInt(o.ClaimTimeLeft) + " s)" +
                        (blocked != null ? "  —  " + blocked : ""), _button))
                    shop.TryClaim(Player, o);
                GUI.enabled = true;
                y += 32 * S;
            }

            // Abas por tipo, grandes para o dedo. A Geral é a principal e mostra tudo.
            y = DrawShopTabs(rect, y);

            // Grade de ícones da aba escolhida (lista reaproveitada: o OnGUI roda várias vezes por quadro).
            var items = _shopItems;
            items.Clear();
            foreach (var item in Player.Db.ItemOrder)
                if (Player.Inventory.ClassAllows(item) && ShopTabs.Contains(_shopTab, item))
                    items.Add(item);
            if ((_selected == null || !items.Contains(_selected)) && items.Count > 0) _selected = items[0];
            if (items.Count == 0)
            {
                _selected = null;
                GUI.Label(new Rect(rect.x + 12 * S, y + 10 * S, gridWidth, 30 * S), "Nenhum item nesta aba.", _small);
            }

            float tile = 76 * S, gap = 10 * S;
            int columns = Mathf.Max(1, Mathf.FloorToInt((gridWidth + gap) / (tile + gap)));
            int rows = Mathf.CeilToInt(items.Count / (float)columns);
            var view = new Rect(rect.x + 12 * S, y, gridWidth + 18 * S, rect.yMax - y - 10 * S);
            var content = new Rect(0, 0, gridWidth, rows * (tile + 20 * S + gap));
            _shopScroll = GUI.BeginScrollView(view, _shopScroll, content);
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var r = new Rect((i % columns) * (tile + gap), (i / columns) * (tile + 20 * S + gap), tile, tile);
                bool selected = item == _selected;
                bool available = shop.Sells(item);
                if (selected) Box(new Rect(r.x - 3 * S, r.y - 3 * S, r.width + 6 * S, r.height + 6 * S), new Color(1f, 0.9f, 0.4f, 0.95f));
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) _selected = item;
                var old = GUI.color;
                if (!available) GUI.color = new Color(1, 1, 1, 0.35f);
                GUI.DrawTexture(r, ItemIcons.Get(item));
                GUI.color = old;
                var owned = Player.Inventory.Find(item.Id);
                if (owned != null)
                    GUI.Label(new Rect(r.x, r.y, r.width - 4 * S, 20 * S), "Nv " + owned.Level,
                        new GUIStyle(_small) { alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Bold });
                GUI.Label(new Rect(r.x - 6 * S, r.yMax, r.width + 12 * S, 20 * S), Player.Inventory.PriceFor(item).ToString(),
                    new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(13 * S) });
            }
            GUI.EndScrollView();

            // Painel lateral com os atributos do item tocado.
            if (_selected != null)
            {
                var detail = new Rect(view.xMax + 12 * S, view.y, rect.xMax - view.xMax - 24 * S, rect.yMax - view.y - 10 * S);
                Box(detail, new Color(1, 1, 1, 0.05f));
                DrawItemDetails(new Rect(detail.x + 10 * S, detail.y + 10 * S, detail.width - 20 * S, detail.height - 20 * S),
                    _selected, Player.Inventory.Find(_selected.Id), shop);
            }
        }

        private ItemDefinition _previewItem;
        private string _previewText;
        private float _previewTime = -1f;

        /// <summary>Texto da prévia de compra, refeito no máximo 4 vezes por segundo (o OnGUI roda várias vezes por quadro).</summary>
        private string PreviewText(ItemDefinition item)
        {
            if (item == _previewItem && Time.unscaledTime - _previewTime < 0.25f) return _previewText;
            _previewItem = item;
            _previewTime = Time.unscaledTime;
            var changes = ItemPreview.Changes(Player.Inventory, item, LevelGrowth.HealthAt(Player.Data.healthLevel1, Player.Level));
            if (changes.Count == 0) return _previewText = null;
            var sb = new System.Text.StringBuilder("Ao comprar:");
            foreach (var ch in changes)
            {
                sb.Append('\n').Append(ItemText.StatName(ch.Stat)).Append(": ")
                  .Append(Plain(ch.Stat, ch.Before)).Append(" → <color=#7CFF7C>").Append(Plain(ch.Stat, ch.After)).Append("</color>");
                if (ch.HitCap) sb.Append("  <color=#FFB347>(teto)</color>");
            }
            return _previewText = sb.ToString();
        }

        private static string Plain(StatType stat, float value) => ItemText.FormatValue(stat, value).TrimStart('+');

        private ShopTab _shopTab = ShopTab.Geral;
        private readonly System.Collections.Generic.List<ItemDefinition> _shopItems = new System.Collections.Generic.List<ItemDefinition>();
        private readonly int[] _tabCounts = new int[ShopTabs.All.Length];
        private readonly string[] _tabLabels = new string[ShopTabs.All.Length];
        private GUIStyle _tab, _tabSelected;

        /// <summary>Linha de abas da loja (com quantos itens cada uma tem). Devolve a altura seguinte livre.</summary>
        private float DrawShopTabs(Rect rect, float y)
        {
            if (_tab == null)
            {
                _tab = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(14 * S), wordWrap = true, fontStyle = FontStyle.Bold };
                _tabSelected = new GUIStyle(_tab);
                _tabSelected.normal.textColor = new Color(1f, 0.85f, 0.3f);
                _tabSelected.normal.background = _tabSelected.active.background;
            }
            var tabs = ShopTabs.All;
            bool changed = false;
            for (int t = 0; t < tabs.Length; t++)
            {
                int count = 0;
                foreach (var item in Player.Db.ItemOrder)
                    if (Player.Inventory.ClassAllows(item) && ShopTabs.Contains(tabs[t], item))
                        count++;
                // O texto só é montado de novo quando a contagem muda.
                if (_tabLabels[t] == null || _tabCounts[t] != count)
                {
                    _tabCounts[t] = count;
                    _tabLabels[t] = ShopTabs.Name(tabs[t]) + "\n" + count;
                }
            }
            float gap = 6 * S, th = 48 * S;
            float tw = (rect.width - 24 * S - gap * (tabs.Length - 1)) / tabs.Length;
            for (int t = 0; t < tabs.Length; t++)
            {
                var r = new Rect(rect.x + 12 * S + t * (tw + gap), y, tw, th);
                bool selected = tabs[t] == _shopTab;
                if (selected) Box(new Rect(r.x, r.yMax - 3 * S, r.width, 3 * S), new Color(1f, 0.85f, 0.3f, 1f));
                GUI.enabled = _tabCounts[t] > 0 || selected;
                if (GUI.Button(r, _tabLabels[t], selected ? _tabSelected : _tab) && !selected)
                {
                    _shopTab = tabs[t];
                    changed = true;
                }
                GUI.enabled = true;
            }
            if (changed)
            {
                _shopScroll = Vector2.zero;
                _selected = null;
            }
            return y + th + 8 * S;
        }

        /// <summary>Ícone, nome, raridade, espaço, cada atributo, efeito e (na loja) o botão de compra.</summary>
        private void DrawItemDetails(Rect r, ItemDefinition item, OwnedItem owned, ShopStation shop)
        {
            float icon = 72 * S;
            GUI.DrawTexture(new Rect(r.x, r.y, icon, icon), ItemIcons.Get(item));
            float tx = r.x + icon + 10 * S, tw = r.xMax - tx;
            GUI.Label(new Rect(tx, r.y, tw, 44 * S), item.Name, new GUIStyle(_label) { wordWrap = true });
            string sub = ItemText.RarityName(item.Rarity) + "  ·  " + ItemText.SlotName(item.Slot);
            if (item.ClassRestriction.HasValue) sub += "  ·  só " + item.ClassRestriction.Value;
            var subStyle = new GUIStyle(_small);
            subStyle.normal.textColor = Color.Lerp(ItemIcons.RarityColor(item.Rarity), Color.white, 0.5f);
            GUI.Label(new Rect(tx, r.y + 46 * S, tw, 24 * S), sub, subStyle);

            float y = r.y + icon + 10 * S;
            int level = owned != null ? owned.Level : 1;
            GUI.Label(new Rect(r.x, y, r.width, 22 * S), owned != null ? "Atributos (nível " + level + " de 3)" : "Atributos", _label);
            y += 24 * S;
            foreach (var line in ItemText.StatLines(item, level))
            {
                GUI.Label(new Rect(r.x + 8 * S, y, r.width - 8 * S, 22 * S), "• " + line, _small);
                y += 21 * S;
            }
            if (item.Stats.Count == 0)
            {
                GUI.Label(new Rect(r.x + 8 * S, y, r.width - 8 * S, 22 * S), "• Sem atributos", _small);
                y += 21 * S;
            }
            if (owned != null && level < Inventory.MaxItemLevel && item.Stats.Count > 0)
            {
                // O ganho de cada atributo ao subir de nível (antes mostrava o total do principal no lugar do ganho).
                string gain = "Melhorando (nível " + (level + 1) + "): " + ItemText.UpgradeGainText(item);
                float gh = _small.CalcHeight(new GUIContent(gain), r.width);
                GUI.Label(new Rect(r.x, y + 4 * S, r.width, gh), gain, _small);
                y += gh + 6 * S;
            }
            if (!string.IsNullOrEmpty(item.Description))
            {
                float dh = _small.CalcHeight(new GUIContent(item.Description), r.width);
                GUI.Label(new Rect(r.x, y + 4 * S, r.width, dh), item.Description, _small);
                y += dh + 6 * S;
            }

            // Ainda não existe venda no jogo, então o painel não promete um valor de venda.
            if (shop == null) return;

            // Prévia: como ficam os atributos depois da compra (verde = ganho, com aviso quando bate no teto).
            string preview = PreviewText(item);
            if (preview != null)
            {
                float ph = _gain.CalcHeight(new GUIContent(preview), r.width);
                float py = Mathf.Min(y + 6 * S, r.yMax - 80 * S - ph);
                GUI.Label(new Rect(r.x, py, r.width, ph), preview, _gain);
            }

            string reason = shop.WhyCannotBuy(Player, item);
            int price = Player.Inventory.PriceFor(item);
            string action = owned != null ? "Melhorar" : "Comprar";
            if (reason != null)
                GUI.Label(new Rect(r.x, r.yMax - 76 * S, r.width, 24 * S), reason, new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter });
            GUI.enabled = reason == null;
            if (GUI.Button(new Rect(r.x, r.yMax - 48 * S, r.width, 48 * S), action + "  ·  " + price + " gold", _button))
                shop.TryBuy(Player, item);
            GUI.enabled = true;
        }

        /// <summary>Por que o jogador não consegue resgatar o item deixado no baú, ou nulo se consegue.</summary>
        private string WhyCannotClaim(ShopStation shop, PurchaseOrder order)
        {
            if (shop.ActiveOrderOf(Player) != null) return "espere sua compra chegar";
            switch (Player.Inventory.CanAdd(order.Item))
            {
                case AddResult.NoFreeSlot: return "sem espaço livre";
                case AddResult.MaxLevel: return "já está no nível 3";
                case AddResult.MythicLimit: return "só 1 mítico por vez";
                default: return null;
            }
        }

        private static string SlotShort(SlotType slot)
        {
            switch (slot)
            {
                case SlotType.Normal: return "Normal";
                case SlotType.Movimentacao: return "Mov.";
                case SlotType.Equipamento: return "Equip.";
                default: return "Raro";
            }
        }

        private void DrawEnd(MatchManager match)
        {
            var st = match.State;
            // Linhas por time (até 5 cada); a caixa cresce com o número de jogadores.
            float line = (match.Champions.Count > 4 ? 24f : 30f) * S, teamH = 28 * S;
            float h = 60 * S + 2 * teamH + match.Champions.Count * line + 110 * S;
            var rect = new Rect(Screen.width / 2f - 280 * S, Screen.height / 2f - h / 2f, 560 * S, h);
            PlayerControls.BlockedRect = rect;
            Box(rect, new Color(0, 0, 0, 0.85f));
            string title = st.Winner == MatchState.Draw ? "Empate" : st.Winner == MatchManager.LocalTeam ? "Vitória!" : "Derrota";
            GUI.Label(new Rect(rect.x, rect.y + 10 * S, rect.width, 40 * S), title, new GUIStyle(_center) { fontSize = Mathf.RoundToInt(32 * S) });
            float y = rect.y + 60 * S;
            var rich = new GUIStyle(_small) { richText = true };
            for (int team = 0; team < MatchSetup.TeamCount; team++)
            {
                string side = team == 0 ? "Azul" : "Vermelho";
                string mark = team == st.Winner ? "  · venceu" : "";
                GUI.Label(new Rect(rect.x + 20 * S, y, rect.width - 40 * S, teamH),
                    "<color=" + (team == 0 ? "#66B3FF" : "#FF6666") + "><b>" + side + (team == MatchManager.LocalTeam ? " (seu time)" : "") +
                    "  ·  " + st.Kills(team) + " abates" + mark + "</b></color>", rich);
                y += teamH;
                foreach (var c in match.Champions)
                {
                    if (c.Team != team) continue;
                    bool mvp = c == match.BestOf(c.Team);
                    string tag = mvp ? (c.Team == st.Winner ? "  [MVP]" : "  [destaque]") : "";
                    string nick = string.IsNullOrEmpty(c.Nickname) ? "" : c.Nickname + " · ";
                    GUI.Label(new Rect(rect.x + 34 * S, y, rect.width - 54 * S, line),
                        nick + c.DisplayName.Split(',')[0] + "  " + c.Kills + "/" + c.Deaths + "/" + c.AssistCount + "  ·  dano " +
                        Mathf.RoundToInt(c.DamageDealtToHeroes) + "  ·  pontos " + match.ScoreOf(c).ToString("0.0") + tag, _small);
                    y += line;
                }
            }
            GUI.Label(new Rect(rect.x, rect.yMax - 100 * S, rect.width, 30 * S),
                "+" + ProfileStore.LastReward + " " + ProfileRules.CurrencyName + "  (total " + ProfileStore.Current.Currency + ")",
                _center);
            if (GUI.Button(new Rect(rect.center.x - 100 * S, rect.yMax - 60 * S, 200 * S, 44 * S), "Voltar ao menu", _button))
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        // ---------- utilidades ----------

        private static string Format(float seconds)
        {
            int s = Mathf.CeilToInt(seconds);
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        private static Vector2 Gui(Vector2 bottomLeft) => new Vector2(bottomLeft.x, Screen.height - bottomLeft.y);

        private void Box(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }

        private void Bar(Rect r, float fraction, Color color, string text)
        {
            Box(r, new Color(0, 0, 0, 0.6f));
            Box(new Rect(r.x, r.y, r.width * Mathf.Clamp01(fraction), r.height), color);
            if (text != null) GUI.Label(r, text, new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter, wordWrap = false });
        }

        private void Circle(Vector2 center, float radius, Color color)
        {
            // Sem textura de círculo no protótipo: um quadrado arredondado pela skin padrão basta.
            var old = GUI.color;
            GUI.color = color;
            GUI.Box(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), GUIContent.none);
            GUI.color = old;
        }
    }
}
