using Arena.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Arena.Game
{
    /// <summary>
    /// HUD da partida em IMGUI, no layout do esboço do Caio (29/11): avisos e placar no topo, minimapa no canto superior
    /// direito com Visão livre, MIC, Áudio de equipe e Chat ao lado, retratos da equipe à esquerda, analógico embaixo à
    /// esquerda, seu campeão com vida, atributos e itens embaixo no centro e os botões de ataque à direita.
    /// Onde fica cada peça, o tamanho e a opacidade vêm do HudLayout, que o jogador muda em Editar HUD,
    /// nas configurações fora da partida.
    /// A arte final fica para depois do protótipo (GDD, Perguntas abertas: Interface).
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
            _topLeft = new GUIStyle(_label) { alignment = TextAnchor.MiddleLeft };
            _topRight = new GUIStyle(_label) { alignment = TextAnchor.MiddleRight, richText = true };
            _feedStyle = new GUIStyle(_small) { wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft };
            _buttonLabel = new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter };
            _commsLabel = new GUIStyle(_small) { alignment = TextAnchor.MiddleRight, wordWrap = false, fontSize = Mathf.RoundToInt(14 * S) };
            _slotLabel = new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(11 * S) };
            _itemLevel = new GUIStyle(_small) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold };
            _chatField = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(16 * S), alignment = TextAnchor.MiddleLeft };
            _tabLevel = new GUIStyle(_small) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(11 * S) };
            _tabStatsStyle = new GUIStyle(_small) { fontSize = Mathf.RoundToInt(12 * S) };
        }

        private GUIStyle _tabLevel, _tabStatsStyle;

        private GUIStyle _gold, _hpText, _chipTag, _chipValue, _gain;
        private GUIStyle _topLeft, _topRight, _feedStyle, _buttonLabel, _commsLabel, _slotLabel, _itemLevel, _chatField;

        private void OnGUI()
        {
            var match = MatchManager.Instance;
            if (Player == null || match == null || match.State == null) return;
            // O fim de partida agora é uma tela das telas fora da partida (Canvas por cima); o HUD sai da frente.
            if (match.State.Phase == MatchPhase.Ended && MenuController.Instance != null) return;
            EnsureStyles();
            PlayerControls.BlockedRect = Rect.zero;
            PlayerControls.PopupRect = Rect.zero;

            HandleKeys();
            DrawSeatBanner(match);
            DrawFeed(match);
            DrawTop(match);
            DrawTeam();
            if (match.State.Phase == MatchPhase.Ended)
            {
                DrawEnd(match);
                return;
            }
            DrawPortrait();
            DrawVitals();
            DrawItems();
            DrawComms(match);
            if (Player.IsDead)
            {
                GUI.Label(new Rect(0, Screen.height * 0.4f, Screen.width, 60 * S),
                    "Renascendo em " + Player.RespawnTimeLeft.ToString("0.0") + " s", _center);
            }
            DrawJoystick();
            DrawButtons();
            DrawShop(match);
            if (_tabOpen) DrawScoreboard(match);
        }

        /// <summary>
        /// Barra do topo do esboço: A/M/A do jogador (abates, mortes, assistências), tempo e abates dos times (o seu
        /// primeiro, em azul). Tocar abre e fecha o placar completo (o mesmo do Tab).
        /// </summary>
        private void DrawTop(MatchManager match)
        {
            var st = match.State;
            var r = HudLayout.Rect(HudElement.TopBar);
            float k = r.height / (44f * S);
            Begin(HudElement.TopBar);
            Box(r, new Color(0, 0, 0, 0.55f));
            float third = r.width / 3f;
            GUI.Label(new Rect(r.x + 10 * S * k, r.y, third, r.height), _amaText, _topLeft);
            GUI.Label(new Rect(r.x + third, r.y, third, r.height), _clockText, _center);
            GUI.Label(new Rect(r.x + 2f * third - 10 * S * k, r.y, third, r.height), _scoreText, _topRight);
            End();
            if (st.Phase != MatchPhase.Ended && GUI.Button(r, GUIContent.none, GUIStyle.none))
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

        // ---------- apresentação do HUD (capturas da HudShowcase) ----------

        /// <summary>Abre ou fecha as janelas do HUD para as capturas da apresentação (não usado no jogo).</summary>
        public void ShowcasePanels(bool scoreboard, bool chat, bool stats, bool firstItem)
        {
            _tabOpen = scoreboard;
            _chatOpen = chat;
            _statsExpanded = stats;
            _inspected = firstItem && Player != null && Player.Inventory.Items.Count > 0 ? Player.Inventory.Items[0] : null;
        }
        private string _tabTitle = "Placar";
        private float _tabTimer;
        private readonly System.Collections.Generic.Dictionary<Champion, string> _tabLine = new System.Collections.Generic.Dictionary<Champion, string>();
        private readonly System.Collections.Generic.Dictionary<Champion, string> _tabStats = new System.Collections.Generic.Dictionary<Champion, string>();
        private readonly System.Collections.Generic.List<Champion> _tabOrder = new System.Collections.Generic.List<Champion>();
        private static readonly StatType[] AllStats = (StatType[])System.Enum.GetValues(typeof(StatType));

        /// <summary>
        /// Tab no teclado abre e fecha o placar completo; Enter abre o chat e envia a mensagem digitada (eventos do
        /// IMGUI: funcionam com os dois sistemas de entrada).
        /// </summary>
        private void HandleKeys()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;
            if (e.keyCode == KeyCode.Tab)
            {
                _tabOpen = !_tabOpen;
                e.Use();
            }
            // Teste da regra de queda (sem online ainda): F9 simula cair da partida e voltar.
            else if (e.keyCode == KeyCode.F9 && MatchManager.Instance != null)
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
            else if ((e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && !_chatOpen)
            {
                _chatOpen = true;
                _focusChat = true;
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
            // O modo, a meta e o multiplicador de gold saíram da barra do topo (esboço) e ficam aqui.
            _tabTitle = "Placar  ·  " + match.ModeLabel + "  ·  meta " + match.State.Rules.KillTarget + " abates  ·  gold x" +
                        GoldRules.Multiplier(match.State.Elapsed).ToString("0.0") + "  ·  A/M/A = abates/mortes/assist.";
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
            // O título para antes do X de fechar.
            GUI.Label(new Rect(rect.x + 14 * S, rect.y + 6 * S, w - 72 * S, 30 * S), _tabTitle, _label);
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
            if (MatchManager.Instance != null) TrackFeed(MatchManager.Instance);
            // Digitando no chat, o teclado não move nem ataca.
            PlayerControls.KeyboardBlocked = _chatOpen;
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
            _statsHeader = _levelText + "   (toque de novo para fechar)";
            RefreshTopAndTeam();
            var sb = new System.Text.StringBuilder();
            foreach (var s in ExtraStats)
            {
                float v = Player.Stats.Get(s);
                if (v <= 0f) continue;
                sb.Append(ItemText.StatName(s)).Append(' ').Append(ItemText.FormatValue(s, v)).Append('\n');
            }
            _extraText = sb.Length > 0 ? sb.ToString().TrimEnd('\n') : "Sem outros atributos de itens ainda.";
        }

        /// <summary>Retrato do seu campeão com o nível; morto, mostra quanto falta para renascer. Tocar abre os atributos.</summary>
        private void DrawPortrait()
        {
            var r = HudLayout.Rect(HudElement.Portrait);
            Begin(HudElement.Portrait);
            Box(new Rect(r.x - 3 * S, r.y - 3 * S, r.width + 6 * S, r.height + 6 * S), new Color(0.4f, 0.7f, 1f, 0.9f));
            if (_playerFace != null) GUI.DrawTexture(r, _playerFace, ScaleMode.ScaleAndCrop);
            else Box(r, new Color(0.12f, 0.11f, 0.16f));
            if (Player.IsDead)
            {
                Box(r, new Color(0f, 0f, 0f, 0.6f));
                GUI.Label(r, _playerRespawnText, _center);
            }
            var badge = new Rect(r.x, r.yMax - 22 * S, r.width, 22 * S);
            Box(badge, new Color(0f, 0f, 0f, 0.65f));
            GUI.Label(badge, _levelBadge, _hpText);
            End();
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) _statsExpanded = !_statsExpanded;
        }

        /// <summary>
        /// Barra de baixo do esboço: atributos em % (dano, poder mágico, crítico, armaduras, velocidade), vida e XP.
        /// Tocar nos atributos abre a lista completa logo acima.
        /// </summary>
        private void DrawVitals()
        {
            if (_healthText == null) Update();
            var r = HudLayout.Rect(HudElement.Vitals);
            float k = r.height / 64f;
            Begin(HudElement.Vitals);
            Box(new Rect(r.x - 4 * k, r.y - 4 * k, r.width + 8 * k, r.height + 8 * k), new Color(0, 0, 0, 0.45f));

            // Atributos numa linha de 6, com cor e sigla.
            float chipGap = 4f * k, chipH = 26f * k;
            float cw = (r.width - 5 * chipGap) / 6f;
            var area = new Rect(r.x, r.y, r.width, chipH);
            for (int i = 0; i < MainStats.Length; i++)
                StatChip(new Rect(r.x + i * (cw + chipGap), r.y, cw, chipH), MainStats[i].Color, MainStats[i].Tag, _statValues[i]);

            DrawHealthBar(new Rect(r.x, r.y + 30f * k, r.width, 24f * k));
            float xpFrac = Player.Xp.XpNeededThisLevel > 0 ? (float)Player.Xp.XpIntoLevel / Player.Xp.XpNeededThisLevel : 1f;
            Bar(new Rect(r.x, r.y + 57f * k, r.width, 6f * k), xpFrac, new Color(0.6f, 0.4f, 1f), null);
            End();

            if (GUI.Button(area, GUIContent.none, GUIStyle.none)) _statsExpanded = !_statsExpanded;
            if (_statsExpanded)
            {
                var items = HudLayout.Rect(HudElement.Items);
                float w = Mathf.Max(r.width, 320 * S);
                _extraContent.text = _extraText;
                float lh = _small.CalcHeight(_extraContent, w - 16 * S);
                float top = Mathf.Min(items.y, r.y) - lh - 50 * S;
                var box = new Rect(r.center.x - w * 0.5f, Mathf.Max(0f, top), w, lh + 40 * S);
                Box(box, new Color(0.05f, 0.05f, 0.1f, 0.9f));
                GUI.Label(new Rect(box.x + 6 * S, box.y + 4 * S, w, 24 * S), _statsHeader, _small);
                GUI.Label(new Rect(box.x + 14 * S, box.y + 28 * S, w - 16 * S, lh), _extraText, _small);
                PlayerControls.PopupRect = box;
                if (GUI.Button(box, GUIContent.none, GUIStyle.none)) _statsExpanded = false;
            }
        }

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

        // ---------- avisos de mortes e abates ----------

        /// <summary>Quanto tempo (s) cada aviso fica na tela; no último segundo ele some aos poucos.</summary>
        private const float FeedShowSeconds = 4f;
        private const int FeedMaxShown = 3;
        private readonly string[] _feedLines = new string[FeedMaxShown];
        private readonly float[] _feedTimes = new float[FeedMaxShown];
        private int _feedCount;
        private string _feedLastSeen;

        /// <summary>
        /// Pega os avisos novos da partida (chamado do Update). Cada um aparece, fica alguns segundos e some, sem ocupar
        /// espaço fixo na tela (Caio, 29/11).
        /// </summary>
        private void TrackFeed(MatchManager match)
        {
            var feed = match.Feed;
            if (feed.Count == 0 || ReferenceEquals(feed[feed.Count - 1], _feedLastSeen)) return;
            // Volta do fim até o último aviso já visto: o que vem depois dele é novo.
            int start = 0;
            for (int i = feed.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(feed[i], _feedLastSeen)) continue;
                start = i + 1;
                break;
            }
            for (int i = start; i < feed.Count; i++) PushFeed(feed[i]);
            _feedLastSeen = feed[feed.Count - 1];
        }

        private void PushFeed(string line)
        {
            if (_feedCount == FeedMaxShown)
            {
                for (int i = 1; i < FeedMaxShown; i++)
                {
                    _feedLines[i - 1] = _feedLines[i];
                    _feedTimes[i - 1] = _feedTimes[i];
                }
                _feedCount--;
            }
            _feedLines[_feedCount] = line;
            _feedTimes[_feedCount] = Time.unscaledTime;
            _feedCount++;
        }

        /// <summary>Avisos recentes à esquerda da barra do topo; os antigos já sumiram.</summary>
        private void DrawFeed(MatchManager match)
        {
            if (_feedCount == 0) return;
            var r = HudLayout.Rect(HudElement.Feed);
            float line = r.height / FeedMaxShown;
            float now = Time.unscaledTime;
            int row = 0;
            for (int i = 0; i < _feedCount; i++)
            {
                float age = now - _feedTimes[i];
                if (age > FeedShowSeconds) continue;
                Begin(HudElement.Feed);
                GUI.color = new Color(1f, 1f, 1f, _alpha * Mathf.Clamp01(FeedShowSeconds - age));
                var lr = new Rect(r.x, r.y + row * line, r.width, line);
                Box(lr, new Color(0f, 0f, 0f, 0.4f * Mathf.Clamp01(FeedShowSeconds - age)));
                GUI.Label(new Rect(lr.x + 6 * S, lr.y, lr.width - 6 * S, lr.height), _feedLines[i], _feedStyle);
                row++;
            }
            End();
        }

        /// <summary>Analógico fixo do esboço; enquanto o dedo segura, desenha onde ele nasceu.</summary>
        private void DrawJoystick()
        {
            if (Controls == null) return;
            Begin(HudElement.Joystick);
            float r = Controls.JoystickRadius;
            if (Controls.JoystickActive)
            {
                Vector2 o = Gui(Controls.JoystickOrigin);
                Vector2 c = Gui(Controls.JoystickCurrent);
                Circle(o, r, new Color(1, 1, 1, 0.2f));
                Circle(o + Vector2.ClampMagnitude(c - o, r), r * 0.45f, new Color(1, 1, 1, 0.55f));
            }
            else
            {
                Vector2 o = HudLayout.Rect(HudElement.Joystick).center;
                Circle(o, r, new Color(1, 1, 1, 0.12f));
                Circle(o, r * 0.45f, new Color(1, 1, 1, 0.3f));
            }
            End();
        }

        private static HudElement ElementOf(PlayerControls.Button b)
        {
            switch (b)
            {
                case PlayerControls.Button.Attack: return HudElement.Attack;
                case PlayerControls.Button.Ability1: return HudElement.Ability1;
                case PlayerControls.Button.Ability2: return HudElement.Ability2;
                case PlayerControls.Button.Special: return HudElement.Special;
                case PlayerControls.Button.Interact: return HudElement.Interact;
                case PlayerControls.Button.SwitchTarget: return HudElement.SwitchTarget;
                default: return HudElement.Flask;
            }
        }

        private void DrawButtons()
        {
            if (Controls == null) return;
            bool locked = Player.LockedTarget != null;
            foreach (var b in Controls.Buttons)
            {
                Vector2 center = Gui(b.Center);
                string label;
                float cooldown = 0f;
                bool specialLocked = false;
                switch (b.Id)
                {
                    case PlayerControls.Button.Attack:
                        label = locked ? _attackLockedLabel : _attackLabel;
                        break;
                    case PlayerControls.Button.Ability1:
                    case PlayerControls.Button.Ability2:
                    case PlayerControls.Button.Special:
                        int slot = b.Id == PlayerControls.Button.Ability1 ? 0 : b.Id == PlayerControls.Button.Ability2 ? 1 : 2;
                        label = _abilityLabels[slot];
                        cooldown = Player.CooldownLeft[slot];
                        specialLocked = slot == Champion.SlotSpecial && !Player.SpecialUnlocked;
                        if (specialLocked) label = "Especial\nnível 4";
                        break;
                    case PlayerControls.Button.Interact:
                        label = "Abrir baú\n(E)";
                        break;
                    case PlayerControls.Button.SwitchTarget:
                        label = "Trocar\nalvo";
                        break;
                    default:
                        label = _flaskLabel;
                        break;
                }
                Color bg = specialLocked ? new Color(0.2f, 0.2f, 0.2f, 0.5f)
                    : cooldown > 0f ? new Color(0.3f, 0.3f, 0.3f, 0.6f)
                    : b.Id == PlayerControls.Button.Special ? new Color(1f, 0.5f, 0.1f, 0.6f)
                    : b.Id == PlayerControls.Button.Interact ? new Color(0.9f, 0.7f, 0.2f, 0.6f)
                    : b.Id == PlayerControls.Button.SwitchTarget && locked ? new Color(1f, 0.3f, 0.25f, 0.6f)
                    : new Color(1, 1, 1, 0.25f);
                Begin(ElementOf(b.Id));
                Circle(center, b.Radius, bg);
                var rect = new Rect(center.x - b.Radius, center.y - b.Radius, b.Radius * 2f, b.Radius * 2f);
                GUI.Label(rect, cooldown > 0f ? CooldownText(cooldown) : label, cooldown > 0f ? _center : _buttonLabel);
                End();
            }
        }

        private static readonly string[] SmallNumbers = BuildNumbers(120);

        private static string[] BuildNumbers(int count)
        {
            var list = new string[count + 1];
            for (int i = 0; i <= count; i++) list[i] = i.ToString();
            return list;
        }

        /// <summary>Segundos restantes sem montar texto novo a cada quadro.</summary>
        private static string CooldownText(float seconds)
        {
            int n = Mathf.CeilToInt(seconds);
            return n >= 0 && n < SmallNumbers.Length ? SmallNumbers[n] : n.ToString();
        }

        // ---------- equipe (coluna da esquerda) ----------

        private const int MaxAllies = 4;
        private readonly Champion[] _allies = new Champion[MaxAllies];
        private readonly Texture[] _allyFaces = new Texture[MaxAllies];
        private int _allyCount;
        private Texture _playerFace;
        private string _amaText = "", _clockText = "", _scoreText = "", _levelBadge = "", _playerRespawnText = "";
        private string _attackLabel = "", _attackLockedLabel = "", _flaskLabel = "";
        private readonly string[] _abilityLabels = new string[3];

        /// <summary>Textos do topo, retratos e rótulos dos botões, 4 vezes por segundo (chamado do Update).</summary>
        private void RefreshTopAndTeam()
        {
            var match = MatchManager.Instance;
            if (match == null || match.State == null) return;
            var st = match.State;
            _amaText = Player.Kills + " / " + Player.Deaths + " / " + Player.AssistCount;
            _clockText = st.Phase == MatchPhase.SuddenDeath
                ? "MORTE SÚBITA " + Mathf.CeilToInt(st.Rules.SuddenDeathSeconds - st.SuddenDeathElapsed)
                : Format(st.TimeLeft);
            int mine = Player.Team, other = Player.Team == 0 ? 1 : 0;
            _scoreText = "<color=#66B3FF>" + st.Kills(mine) + "</color>  X  <color=#FF6666>" + st.Kills(other) + "</color>";
            _levelBadge = "Nv " + Player.Level;
            _playerRespawnText = Mathf.CeilToInt(Player.RespawnTimeLeft) + " s";
            _playerFace = ChampionPortraits.Get(Player.Data);
            _attackLabel = Player.Data.basicAttack.name + "\n(J)";
            _attackLockedLabel = Player.Data.basicAttack.name + "\n(alvo travado)";
            _flaskLabel = "Frasco " + Player.Inventory.Consumables + "\n(Q)";
            for (int slot = 0; slot < 3; slot++)
            {
                var a = Player.Abilities[slot];
                _abilityLabels[slot] = (a != null ? a.name : "-") + "\n(" + (slot == 0 ? "K" : slot == 1 ? "L" : "Espaço") + ")";
            }

            _allyCount = 0;
            var list = match.Champions;
            for (int i = 0; i < list.Count && _allyCount < MaxAllies; i++)
            {
                var c = list[i];
                if (c == null || c == Player || c.Team != Player.Team) continue;
                _allies[_allyCount] = c;
                // Pede o retrato aqui (Update), não no OnGUI: a primeira vez monta o modelo e a câmera.
                _allyFaces[_allyCount] = ChampionPortraits.Get(c.Data);
                _allyCount++;
            }
        }

        /// <summary>Retratos dos aliados com a vida; morto, escurece e mostra o tempo para renascer. Vazia no 1x1.</summary>
        private void DrawTeam()
        {
            if (_allyCount == 0) return;
            var r = HudLayout.Rect(HudElement.Team);
            float slot = r.height / 5f;
            float face = Mathf.Min(r.width, slot - 10f * S);
            Begin(HudElement.Team);
            for (int i = 0; i < _allyCount; i++)
            {
                var c = _allies[i];
                if (c == null) continue;
                var fr = new Rect(r.center.x - face * 0.5f, r.y + i * slot, face, face);
                Box(new Rect(fr.x - 2 * S, fr.y - 2 * S, fr.width + 4 * S, fr.height + 4 * S), new Color(0.4f, 0.7f, 1f, 0.9f));
                if (_allyFaces[i] != null) GUI.DrawTexture(fr, _allyFaces[i], ScaleMode.ScaleAndCrop);
                float hp = c.MaxHealth > 0f ? Mathf.Clamp01(c.Health / c.MaxHealth) : 0f;
                Bar(new Rect(fr.x, fr.yMax + 2 * S, fr.width, 5 * S), hp, new Color(0.25f, 0.8f, 0.3f), null);
                if (c.IsDead)
                {
                    Box(fr, new Color(0f, 0f, 0f, 0.65f));
                    GUI.Label(fr, CooldownText(c.RespawnTimeLeft), _center);
                }
            }
            End();
        }

        // ---------- visão livre, voz e chat ----------

        private bool _micOn, _teamAudioOn = true, _chatOpen, _chatToAll, _focusChat;
        private string _chatText = "";
        private const int ChatMaxLength = 80;
        private const string ChatField = "ChatDaPartida";
        private static readonly string[] QuickChat = { "Atacar!", "Recuar!", "Preciso de ajuda", "Indo na loja", "Inimigo sumiu" };

        /// <summary>
        /// Coluna ao lado do minimapa: Visão livre, MIC, Áudio de equipe e Chat. Voz e chat ainda não passam pela rede
        /// (entram com o Photon): os botões guardam o estado e as mensagens aparecem nos seus avisos.
        /// </summary>
        private void DrawComms(MatchManager match)
        {
            var r = HudLayout.Rect(HudElement.Comms);
            float row = r.height / 4f;
            Begin(HudElement.Comms);
            CommsButton(r, 0, row, FollowCamera.FreeLook ? "Visão livre: ligada" : "Visão livre", FollowCamera.FreeLook, out bool freeLook);
            CommsButton(r, 1, row, _micOn ? "MIC ligado" : "MIC", _micOn, out bool mic);
            CommsButton(r, 2, row, _teamAudioOn ? "Áudio de equipe" : "Áudio de equipe: mudo", _teamAudioOn, out bool audio);
            CommsButton(r, 3, row, "Chat", _chatOpen, out bool chat);
            End();
            if (freeLook) FollowCamera.SetFreeLook(!FollowCamera.FreeLook);
            if (mic) _micOn = !_micOn;
            if (audio) _teamAudioOn = !_teamAudioOn;
            if (chat)
            {
                _chatOpen = !_chatOpen;
                _focusChat = _chatOpen;
            }
            if (Player.IsDead && FollowCamera.FreeLook) FollowCamera.SetFreeLook(false);
            if (_chatOpen) DrawChat(match, r);
        }

        /// <summary>
        /// Chat: texto livre para a equipe ou para todos (os dois times) e mensagens rápidas. Enter envia, Esc fecha.
        /// No celular, tocar no campo abre o teclado do aparelho.
        /// </summary>
        private void DrawChat(MatchManager match, Rect comms)
        {
            float w = 300 * S, line = 40 * S, pad = 8 * S;
            float h = 34 * S + line + pad + line + pad + QuickChat.Length * (line + 2 * S) + pad;
            var panel = new Rect(Mathf.Max(0f, comms.x - w - 10 * S), comms.y, w, h);
            Box(panel, new Color(0.05f, 0.05f, 0.1f, 0.92f));
            PlayerControls.PopupRect = panel;
            float y = panel.y + 4 * S, half = (w - 3 * pad) / 2f;
            GUI.Label(new Rect(panel.x + pad, y, w - 2 * pad - 36 * S, 28 * S), "Chat", _small);
            if (GUI.Button(new Rect(panel.xMax - pad - 32 * S, y, 32 * S, 28 * S), "X", _button)) { _chatOpen = false; return; }
            y += 30 * S;
            if (GUI.Button(new Rect(panel.x + pad, y, half, line), _chatToAll ? "Equipe" : "» Equipe", _button)) _chatToAll = false;
            if (GUI.Button(new Rect(panel.x + 2 * pad + half, y, half, line), _chatToAll ? "» Todos" : "Todos", _button)) _chatToAll = true;
            y += line + pad;

            // Enter e Esc são lidos antes do campo, que engoliria a tecla.
            var e = Event.current;
            bool send = false;
            if (e.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() == ChatField)
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { send = true; e.Use(); }
                else if (e.keyCode == KeyCode.Escape) { _chatOpen = false; e.Use(); GUI.FocusControl(null); return; }
            }
            GUI.SetNextControlName(ChatField);
            _chatText = GUI.TextField(new Rect(panel.x + pad, y, w - 3 * pad - 80 * S, line), _chatText, ChatMaxLength, _chatField);
            if (_focusChat)
            {
                GUI.FocusControl(ChatField);
                _focusChat = false;
            }
            if (GUI.Button(new Rect(panel.xMax - pad - 80 * S, y, 80 * S, line), "Enviar", _button)) send = true;
            if (send) SendChat(match, _chatText);
            y += line + pad;

            for (int i = 0; i < QuickChat.Length; i++)
            {
                if (GUI.Button(new Rect(panel.x + pad, y, w - 2 * pad, line), QuickChat[i], _button)) SendChat(match, QuickChat[i]);
                y += line + 2 * S;
            }
        }

        /// <summary>Por enquanto a mensagem só aparece nos seus avisos; com a rede vai para a equipe ou para os dois times.</summary>
        private void SendChat(MatchManager match, string text)
        {
            if (string.IsNullOrEmpty(text) || text.Trim().Length == 0) return;
            string who = string.IsNullOrEmpty(Player.Nickname) ? "Você" : Player.Nickname;
            match.AddFeed((_chatToAll ? "[Todos] " : "[Equipe] ") + who + ": " + text.Trim());
            _chatText = "";
            _chatOpen = false;
            GUI.FocusControl(null);
        }

        private void CommsButton(Rect r, int index, float row, string label, bool on, out bool clicked)
        {
            float radius = row * 0.4f;
            var line = new Rect(r.x, r.y + index * row, r.width, row);
            Vector2 c = new Vector2(line.xMax - radius - 2 * S, line.center.y);
            Circle(c, radius, on ? new Color(0.35f, 0.8f, 0.45f, 0.85f) : new Color(1f, 1f, 1f, 0.3f));
            GUI.Label(new Rect(line.x, line.y, line.width - radius * 2f - 8 * S, line.height), label, _commsLabel);
            clicked = GUI.Button(line, GUIContent.none, GUIStyle.none);
        }

        private readonly GUIContent _extraContent = new GUIContent();
        private string _statsHeader = "";

        /// <summary>
        /// Os 7 espaços de itens em ícones e o gold, logo acima da barra de vida. Tocar num item mostra os atributos
        /// dele numa janela acima.
        /// </summary>
        private void DrawItems()
        {
            var area = HudLayout.Rect(HudElement.Items);
            float tile = area.height, gap = 5f * area.height / 40f;
            float x = area.x, y = area.y;
            Begin(HudElement.Items);
            Box(new Rect(area.x - 4 * S, area.y - 4 * S, area.width + 8 * S, area.height + 8 * S), new Color(0, 0, 0, 0.45f));

            _usedItems.Clear();
            for (int i = 0; i < SlotOrder.Length; i++)
            {
                var r = new Rect(x + i * (tile + gap), y, tile, tile);
                OwnedItem owned = null;
                var inventory = Player.Inventory.Items;
                for (int k = 0; k < inventory.Count; k++)
                {
                    var it = inventory[k];
                    if (it.Definition.Slot == SlotOrder[i] && !_usedItems.Contains(it))
                    {
                        owned = it;
                        _usedItems.Add(it);
                        break;
                    }
                }
                if (owned == null)
                {
                    Box(r, new Color(1, 1, 1, 0.08f));
                    GUI.Label(r, SlotShort(SlotOrder[i]), _slotLabel);
                    continue;
                }
                bool selected = _inspected == owned;
                if (selected) Box(new Rect(r.x - 2 * S, r.y - 2 * S, r.width + 4 * S, r.height + 4 * S), new Color(1f, 0.9f, 0.4f, 0.9f));
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) _inspected = selected ? null : owned;
                GUI.DrawTexture(r, ItemIcons.Get(owned.Definition));
                if (owned.Level > 1)
                    GUI.Label(new Rect(r.x, r.yMax - 16 * S, r.width - 3 * S, 16 * S), LevelTag(owned.Level), _itemLevel);
            }
            float goldX = x + SlotOrder.Length * (tile + gap);
            // Mais alto que o espaço dos itens para as letras de baixo ("g") não serem cortadas.
            GUI.Label(new Rect(goldX, y - 8 * S, area.xMax - goldX, tile + 16 * S), _goldText, _gold);
            End();

            // Janela de detalhes acima dos itens (fecha ao morrer).
            if (Player.IsDead) _inspected = null;
            if (_inspected != null && !IsOwned(Player.Inventory.Items, _inspected)) _inspected = null;
            if (_inspected != null && (Controls == null || Controls.OpenShop == null))
            {
                float dw = 300 * S, dh = 300 * S;
                var detail = new Rect(Mathf.Clamp(area.center.x - dw * 0.5f, 0f, Screen.width - dw), Mathf.Max(0f, area.y - dh - 12 * S), dw, dh);
                Box(detail, new Color(0.05f, 0.05f, 0.1f, 0.9f));
                DrawItemDetails(new Rect(detail.x + 10 * S, detail.y + 10 * S, detail.width - 20 * S, detail.height - 20 * S),
                    _inspected.Definition, _inspected, null);
                PlayerControls.PopupRect = detail;
            }
        }

        private static readonly SlotType[] SlotOrder =
        {
            SlotType.Normal, SlotType.Normal, SlotType.Normal, SlotType.Movimentacao,
            SlotType.Equipamento, SlotType.Raro, SlotType.Raro,
        };

        private static bool IsOwned(System.Collections.Generic.IReadOnlyList<OwnedItem> list, OwnedItem item)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == item) return true;
            return false;
        }

        private readonly System.Collections.Generic.List<OwnedItem> _usedItems = new System.Collections.Generic.List<OwnedItem>();
        private static readonly string[] LevelTags = { "", "", "+1", "+2", "+3", "+4" };

        private static string LevelTag(int level) => level >= 0 && level < LevelTags.Length ? LevelTags[level] : "+" + (level - 1);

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

        /// <summary>Opacidade da peça do HUD sendo desenhada (escolhida pelo jogador em Editar HUD).</summary>
        private float _alpha = 1f;

        private void Begin(HudElement e)
        {
            _alpha = HudLayout.Opacity(e);
            GUI.color = new Color(1f, 1f, 1f, _alpha);
        }

        private void End()
        {
            _alpha = 1f;
            GUI.color = Color.white;
        }

        private void Box(Rect r, Color c)
        {
            var old = GUI.color;
            c.a *= _alpha;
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
            color.a *= _alpha;
            GUI.color = color;
            GUI.Box(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), GUIContent.none);
            GUI.color = old;
        }
    }
}
