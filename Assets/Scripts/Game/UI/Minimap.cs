using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Minimapa (Caio, 29/11), no canto superior direito, logo abaixo do inventário.
    /// Mostra o mapa inteiro com a névoa de guerra do time (o que ninguém do time vê fica escuro), todas as lojas
    /// (as míticas em destaque, douradas e maiores), os acampamentos, os renascimentos, os aliados e os inimigos
    /// que algum aliado está vendo agora (GDD: visão compartilhada; quem leva golpe fica revelado 2 s).
    /// O fundo é uma textura de 1 pixel por metro montada a partir da grade da névoa e refeita 5 vezes por segundo,
    /// sem alocação por quadro.
    /// </summary>
    public sealed class Minimap : MonoBehaviour
    {
        /// <summary>Jogador local (dono da visão mostrada).</summary>
        public Champion Player;

        private const float RefreshInterval = 0.2f;
        /// <summary>Largura do minimapa em pixels de referência (tela de 720 de altura); a altura segue a proporção do mapa.</summary>
        private const float ReferenceWidth = 230f;
        /// <summary>Altura de referência onde o minimapa começa (abaixo do inventário).</summary>
        private const float ReferenceTop = 158f;

        private static readonly Color32 Ground = new Color32(78, 92, 76, 255);
        private static readonly Color32 HighGround = new Color32(112, 124, 100, 255);
        private static readonly Color32 Wall = new Color32(28, 28, 34, 255);
        private static readonly Color32 FogTint = new Color32(16, 20, 36, 255);

        private static readonly Color Ally = new Color(0.3f, 0.6f, 1f);
        private static readonly Color Enemy = new Color(1f, 0.3f, 0.25f);
        private static readonly Color Common = new Color(0.95f, 0.95f, 0.95f);
        private static readonly Color Mythic = new Color(1f, 0.8f, 0.2f);
        private static readonly Color Camp = new Color(0.95f, 0.6f, 0.25f, 0.8f);

        private Texture2D _map;
        private Color32[] _pixels;
        private Texture2D _dot;
        private Texture2D _white;
        private FogOfWar _fog;
        private float _timer;

        private void Awake()
        {
            _white = Texture2D.whiteTexture;
            _dot = MakeDot(32);
        }

        private void OnDestroy()
        {
            if (_map != null) Destroy(_map);
            if (_dot != null) Destroy(_dot);
        }

        private void Update()
        {
            if (FogOfWar.Instance != _fog)
            {
                _fog = FogOfWar.Instance;
                BuildTexture();
            }
            if (_fog == null) return;
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = RefreshInterval;
            Refresh();
        }

        private void BuildTexture()
        {
            if (_map != null) Destroy(_map);
            _map = null;
            if (_fog == null || _fog.Grid == null) return;
            var g = _fog.Grid;
            _pixels = new Color32[g.CellCount];
            _map = new Texture2D(g.Columns, g.Rows, TextureFormat.RGBA32, false)
            {
                name = "Minimapa",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            Refresh();
        }

        /// <summary>Pinta cada célula: chão, platô ou parede, escurecido pela névoa do time.</summary>
        private void Refresh()
        {
            if (_map == null) return;
            var g = _fog.Grid;
            var seen = _fog.Values;
            for (int i = 0; i < _pixels.Length; i++)
            {
                Color32 c = g.IsBlocked(i) ? Wall : g.HeightOf(i) > VisionRules.HighGroundStep ? HighGround : Ground;
                float t = seen[i] / 255f;
                // Névoa: 35% do brilho e um pouco de azul (o mesmo jeito da névoa na tela); visto = cor cheia.
                byte r = (byte)Mathf.Lerp(c.r * 0.35f + FogTint.r * 0.5f, c.r, t);
                byte gg = (byte)Mathf.Lerp(c.g * 0.35f + FogTint.g * 0.5f, c.g, t);
                byte b = (byte)Mathf.Lerp(c.b * 0.35f + FogTint.b * 0.5f, c.b, t);
                _pixels[i] = new Color32(r, gg, b, 255);
            }
            _map.SetPixels32(_pixels);
            _map.Apply(false);
        }

        private float S => Screen.height / 720f;

        private void OnGUI()
        {
            if (_map == null || Player == null || Event.current.type != EventType.Repaint) return;
            var match = MatchManager.Instance;
            if (match == null) return;

            float w = ReferenceWidth * S;
            float h = w * ArenaLayout.Width / ArenaLayout.Length;
            var area = new Rect(Screen.width - w - 12 * S, ReferenceTop * S, w, h);

            DrawRect(new Rect(area.x - 3 * S, area.y - 3 * S, area.width + 6 * S, area.height + 6 * S), new Color(0f, 0f, 0f, 0.6f));
            GUI.DrawTexture(area, _map, ScaleMode.StretchToFill);

            // Renascimentos (azul e vermelho).
            Marker(area, ArenaLayout.SpawnBlue, 9f, new Color(0.2f, 0.4f, 0.9f, 0.6f));
            Marker(area, ArenaLayout.SpawnRed, 9f, new Color(0.9f, 0.25f, 0.25f, 0.6f));
            // Acampamentos.
            var camps = ArenaLayout.Camps;
            for (int i = 0; i < camps.Length; i++) Marker(area, camps[i].Center, 5f, Camp);
            // Lojas: todas aparecem; as míticas em destaque.
            var commons = ArenaLayout.CommonShops;
            for (int i = 0; i < commons.Length; i++) Square(area, commons[i], 6f, Common);
            var mythics = ArenaLayout.MythicShops;
            for (int i = 0; i < mythics.Length; i++)
            {
                Square(area, mythics[i], 11f, Color.black);
                Square(area, mythics[i], 9f, Mythic);
            }

            // Heróis: aliados sempre; inimigos só se algum aliado vê agora (ou foram revelados por um golpe).
            var champions = match.Champions;
            for (int i = 0; i < champions.Count; i++)
            {
                var c = champions[i];
                if (c == null || c.IsDead) continue;
                bool ally = c.Team == Player.Team;
                if (!ally && !VisionSystem.IsVisibleTo(Player.Team, c)) continue;
                float size = c == Player ? 12f : 10f;
                if (c == Player) Marker(area, c.transform.position, size + 4f, Color.white);
                Marker(area, c.transform.position, size, ally ? Ally : Enemy);
            }
        }

        private Vector2 ToMinimap(Rect area, Vector3 world)
        {
            float u = (world.x + ArenaLayout.Length * 0.5f) / ArenaLayout.Length;
            float v = (world.z + ArenaLayout.Width * 0.5f) / ArenaLayout.Width;
            return new Vector2(area.x + u * area.width, area.yMax - v * area.height);
        }

        private void Marker(Rect area, Vector3 world, float size, Color color)
        {
            Vector2 p = ToMinimap(area, world);
            float s = size * S;
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(p.x - s * 0.5f, p.y - s * 0.5f, s, s), _dot);
            GUI.color = old;
        }

        private void Square(Rect area, Vector3 world, float size, Color color)
        {
            Vector2 p = ToMinimap(area, world);
            float s = size * S;
            DrawRect(new Rect(p.x - s * 0.5f, p.y - s * 0.5f, s, s), color);
        }

        private void DrawRect(Rect r, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }

        /// <summary>Círculo branco com borda suave, usado para os pontos (tingido com GUI.color).</summary>
        private static Texture2D MakeDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Ponto do minimapa", filterMode = FilterMode.Bilinear };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                float a = Mathf.Clamp01(r - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(false);
            return tex;
        }
    }
}
