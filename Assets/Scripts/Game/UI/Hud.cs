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
        }

        private void OnGUI()
        {
            var match = MatchManager.Instance;
            if (Player == null || match == null || match.State == null) return;
            EnsureStyles();
            PlayerControls.BlockedRect = Rect.zero;

            DrawTop(match);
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
                "Meta: " + st.Rules.KillTarget + " abates  ·  gold x" + GoldRules.Multiplier(st.Elapsed).ToString("0.0"), new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter });
        }

        private void DrawPlayerPanel()
        {
            float x = 12 * S, y = 10 * S, w = 300 * S;
            Box(new Rect(x - 6 * S, y - 4 * S, w + 12 * S, 132 * S), new Color(0, 0, 0, 0.5f));
            GUI.Label(new Rect(x, y, w, 26 * S), Player.Data.name + "  ·  nível " + Player.Level, _label);
            Bar(new Rect(x, y + 30 * S, w, 18 * S), Player.Health / Player.MaxHealth, new Color(0.25f, 0.8f, 0.3f),
                Mathf.CeilToInt(Player.Health) + " / " + Mathf.CeilToInt(Player.MaxHealth) +
                (Player.Shield > 0 ? "  (+" + Mathf.CeilToInt(Player.Shield) + " escudo)" : ""));
            float xpFrac = Player.Xp.XpNeededThisLevel > 0 ? (float)Player.Xp.XpIntoLevel / Player.Xp.XpNeededThisLevel : 1f;
            Bar(new Rect(x, y + 52 * S, w, 10 * S), xpFrac, new Color(0.6f, 0.4f, 1f), null);
            GUI.Label(new Rect(x, y + 66 * S, w, 24 * S), "Gold: " + Player.Wallet.Gold, _label);
            GUI.Label(new Rect(x, y + 92 * S, w, 40 * S),
                "Dano " + Mathf.RoundToInt(Player.BasicDamage) + "  ·  PM " + Mathf.RoundToInt(Player.Stats.Get(StatType.MagicPower)) +
                "  ·  Vel " + Player.MoveSpeed.ToString("0.0") + (Player.Status.Invisible ? "  ·  INVISÍVEL" : "") +
                (Player.Status.SpawnProtected ? "  ·  protegido" : ""), _small);
        }

        private void DrawFeed(MatchManager match)
        {
            float y = 150 * S;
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

        private void DrawInventory()
        {
            float w = 230 * S, x = Screen.width - w - 12 * S, y = 10 * S;
            var items = Player.Inventory.Items;
            Box(new Rect(x - 6 * S, y - 4 * S, w + 12 * S, (32 + 22 * Mathf.Max(1, items.Count)) * S), new Color(0, 0, 0, 0.5f));
            GUI.Label(new Rect(x, y, w, 24 * S), "Itens", _label);
            y += 26 * S;
            if (items.Count == 0) GUI.Label(new Rect(x, y, w, 22 * S), "(vazio)", _small);
            foreach (var item in items)
            {
                GUI.Label(new Rect(x, y, w, 22 * S), item.Definition.Name + (item.Level > 1 ? " +" + (item.Level - 1) : ""), _small);
                y += 22 * S;
            }
        }

        private void DrawShop(MatchManager match)
        {
            var shop = Controls != null ? Controls.OpenShop : null;
            if (shop == null) return;
            float w = 520 * S, h = 360 * S;
            var rect = new Rect(Screen.width / 2f - w / 2f, 80 * S, w, h);
            PlayerControls.BlockedRect = rect;
            Box(rect, new Color(0.05f, 0.05f, 0.1f, 0.85f));
            GUI.Label(new Rect(rect.x + 10 * S, rect.y + 6 * S, w, 26 * S),
                (shop.Kind == ShopKind.Mitica ? "Baú mítico" : "Baú") + "  ·  gold " + Player.Wallet.Gold, _label);
            if (GUI.Button(new Rect(rect.xMax - 110 * S, rect.y + 6 * S, 100 * S, 30 * S), "Fechar", _button))
                Controls.CloseShop();

            float y = rect.y + 36 * S;
            var order = shop.ActiveOrderOf(Player);
            if (order != null)
            {
                Bar(new Rect(rect.x + 10 * S, y, w - 20 * S, 18 * S), order.Progress, new Color(1f, 0.8f, 0.2f),
                    "Entregando " + order.Item.Name + " (morrer agora deixa o item na loja)");
                y += 24 * S;
            }
            foreach (var o in shop.Orders)
            {
                if (o.State != PurchaseState.Claimable) continue;
                bool usable = !o.Item.ClassRestriction.HasValue || o.Item.ClassRestriction.Value == Player.Class;
                if (GUI.Button(new Rect(rect.x + 10 * S, y, w - 20 * S, 28 * S),
                        (usable ? "Resgatar " : "Destruir ") + o.Item.Name + " (" + Mathf.CeilToInt(o.ClaimTimeLeft) + " s)", _button))
                    shop.TryClaim(Player, o);
                y += 32 * S;
            }

            var view = new Rect(rect.x + 6 * S, y, w - 12 * S, rect.yMax - y - 6 * S);
            var content = new Rect(0, 0, view.width - 20 * S, match.Champions.Count > 0 ? 40 * S * Player.Db.ItemOrder.Count : 0);
            _shopScroll = GUI.BeginScrollView(view, _shopScroll, content);
            float iy = 0f;
            foreach (var item in Player.Db.ItemOrder)
            {
                if (item.ClassRestriction.HasValue && item.ClassRestriction.Value != Player.Class) continue;
                string reason = shop.WhyCannotBuy(Player, item);
                int price = Player.Inventory.PriceFor(item);
                bool owned = Player.Inventory.Find(item.Id) != null;
                string text = item.Name + "  ·  " + RarityName(item.Rarity) + "  ·  " + price + (owned ? " (melhorar)" : "") +
                              "\n" + StatsText(item) + (reason != null ? "  —  " + reason : "");
                GUI.enabled = reason == null;
                if (GUI.Button(new Rect(0, iy, content.width, 38 * S), text, _button)) shop.TryBuy(Player, item);
                GUI.enabled = true;
                iy += 40 * S;
            }
            GUI.EndScrollView();
        }

        private void DrawEnd(MatchManager match)
        {
            var st = match.State;
            var rect = new Rect(Screen.width / 2f - 260 * S, Screen.height / 2f - 160 * S, 520 * S, 320 * S);
            PlayerControls.BlockedRect = rect;
            Box(rect, new Color(0, 0, 0, 0.85f));
            string title = st.Winner == MatchState.Draw ? "Empate" : st.Winner == MatchManager.LocalTeam ? "Vitória!" : "Derrota";
            GUI.Label(new Rect(rect.x, rect.y + 10 * S, rect.width, 40 * S), title, new GUIStyle(_center) { fontSize = Mathf.RoundToInt(32 * S) });
            float y = rect.y + 60 * S;
            foreach (var c in match.Champions)
            {
                bool mvp = c == match.BestOf(c.Team);
                string tag = mvp ? (c.Team == st.Winner ? "  [MVP]" : "  [destaque]") : "";
                GUI.Label(new Rect(rect.x + 20 * S, y, rect.width - 40 * S, 26 * S),
                    c.DisplayName + "  " + c.Kills + "/" + c.Deaths + "/" + c.AssistCount + "  ·  dano " +
                    Mathf.RoundToInt(c.DamageDealtToHeroes) + "  ·  pontos " + match.ScoreOf(c).ToString("0.0") + tag, _small);
                y += 30 * S;
            }
            if (GUI.Button(new Rect(rect.center.x - 100 * S, rect.yMax - 60 * S, 200 * S, 44 * S), "Jogar de novo", _button))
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

        private static string RarityName(Rarity r)
        {
            switch (r)
            {
                case Rarity.Comum: return "Comum";
                case Rarity.Incomum: return "Incomum";
                case Rarity.Epico: return "Épico";
                case Rarity.Raro: return "Raro";
                default: return "Mítico";
            }
        }

        private static string StatsText(ItemDefinition item)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (var s in item.Stats)
                parts.Add(StatName(s.Stat) + (StatTypeInfo.IsFlat(s.Stat) ? " +" + s.Value : " " + Mathf.RoundToInt(s.Value * 1000f) / 10f + "%"));
            if (!string.IsNullOrEmpty(item.Description)) parts.Add(item.Description);
            return string.Join(", ", parts.ToArray());
        }

        private static string StatName(StatType stat)
        {
            switch (stat)
            {
                case StatType.Damage: return "Dano";
                case StatType.MaxHealth: return "Vida";
                case StatType.MagicPower: return "Poder mágico";
                case StatType.CritChance: return "Crítico";
                case StatType.Bleed: return "Sangramento";
                case StatType.Lifesteal: return "Vampirismo";
                case StatType.PhysicalArmor: return "Armadura física";
                case StatType.MagicArmor: return "Armadura mágica";
                case StatType.MoveSpeed: return "Vel. movimento";
                case StatType.AttackSpeed: return "Vel. ataque";
                case StatType.PhysicalPenetration: return "Penetração física";
                case StatType.MagicPenetration: return "Penetração mágica";
                case StatType.AntiHeal: return "Anti-cura";
                case StatType.AntiCrit: return "Anti-crítico";
                case StatType.AntiBleed: return "Anti-sangramento";
                case StatType.MaxHealthDamage: return "Dano por vida máx.";
                case StatType.SlowOnHit: return "Lentidão no golpe";
                case StatType.SpecialDamage: return "Dano da especial";
                case StatType.AbilityDamage: return "Dano de habilidade";
                default: return stat.ToString();
            }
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
