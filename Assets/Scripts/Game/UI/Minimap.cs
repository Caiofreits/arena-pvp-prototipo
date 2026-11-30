using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Minimapa (Caio, 29/11), no canto superior direito (posição do HUD, que o jogador pode mudar).
    /// Só a visão do jogador e dos aliados aparece; o resto fica encoberto pela névoa de guerra. Por cima vão todas as
    /// lojas (GDD: sempre no minimapa; as míticas em destaque, douradas e maiores), os renascimentos, os acampamentos
    /// que o time está vendo, os aliados e os inimigos que algum aliado vê agora (quem leva golpe fica revelado 2 s).
    /// Interativo: segurando o dedo (ou o mouse) no minimapa, abre ao lado uma janela com a vista da câmera daquele
    /// ponto, com a mesma névoa; soltar fecha. A câmera da janela só renderiza enquanto ela está aberta.
    /// O fundo é uma textura de 1 pixel por metro montada a partir da grade da névoa e refeita 5 vezes por segundo,
    /// sem alocação por quadro.
    /// </summary>
    public sealed class Minimap : MonoBehaviour
    {
        /// <summary>Jogador local (dono da visão mostrada).</summary>
        public Champion Player;

        private const float RefreshInterval = 0.2f;

        private static readonly Color32 Ground = new Color32(78, 92, 76, 255);
        private static readonly Color32 HighGround = new Color32(112, 124, 100, 255);
        private static readonly Color32 Wall = new Color32(28, 28, 34, 255);
        /// <summary>Cor da névoa que encobre o que o time não vê (só um traço do relevo aparece por baixo).</summary>
        private static readonly Color32 FogCover = new Color32(20, 24, 38, 255);
        private const float FogTerrainHint = 0.12f;
        /// <summary>Janela de espiar: tamanho de referência e resolução da imagem (baixa, para pesar pouco no celular).</summary>
        private const float PeekReferenceWidth = 360f;
        private const int PeekTextureWidth = 448;
        private const int PeekTextureHeight = 252;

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
        private Camera _peekCamera;
        private RenderTexture _peekTexture;
        private Vector3 _peekPoint;
        private bool _peeking;

        private void Awake()
        {
            _white = Texture2D.whiteTexture;
            _dot = MakeDot(32);
        }

        private void OnDestroy()
        {
            if (_map != null) Destroy(_map);
            if (_dot != null) Destroy(_dot);
            if (_peekCamera != null) Destroy(_peekCamera.gameObject);
            if (_peekTexture != null) _peekTexture.Release();
            PlayerControls.MinimapRect = Rect.zero;
        }

        /// <summary>Câmera da janela de espiar: mesma lente e ângulo da câmera de jogo, desligada até segurar o minimapa.</summary>
        private void EnsurePeekCamera()
        {
            if (_peekCamera != null) return;
            _peekTexture = new RenderTexture(PeekTextureWidth, PeekTextureHeight, 16) { name = "Espiar pelo minimapa" };
            _peekCamera = new GameObject("Câmera do minimapa").AddComponent<Camera>();
            _peekCamera.transform.SetParent(transform, false);
            _peekCamera.fieldOfView = FollowCamera.FieldOfView;
            _peekCamera.nearClipPlane = 0.5f;
            _peekCamera.farClipPlane = 200f;
            _peekCamera.targetTexture = _peekTexture;
            // Mesmo fundo da câmera de jogo (cor sólida da névoa do mapa).
            var main = Camera.main;
            if (main != null)
            {
                _peekCamera.clearFlags = main.clearFlags;
                _peekCamera.backgroundColor = main.backgroundColor;
                _peekCamera.cullingMask = main.cullingMask;
            }
            _peekCamera.enabled = false;
        }

        /// <summary>Liga a câmera de espiar no ponto do mapa sob o dedo, ou desliga ao soltar.</summary>
        private void UpdatePeek()
        {
            bool hold = PlayerControls.MinimapHeld && _map != null && PlayerControls.MinimapRect.width > 0f;
            if (hold)
            {
                EnsurePeekCamera();
                Rect area = PlayerControls.MinimapRect;
                Vector2 p = PlayerControls.MinimapHoldPosition;
                float u = Mathf.Clamp01((p.x - area.x) / area.width);
                float v = Mathf.Clamp01((area.yMax - p.y) / area.height);
                _peekPoint = new Vector3((u - 0.5f) * ArenaLayout.Length, 0f, (v - 0.5f) * ArenaLayout.Width);
                _peekPoint.y = ArenaGround.HeightAt(_peekPoint);
                Vector3 offset = FollowCamera.DefaultOffset;
                _peekCamera.transform.position = _peekPoint + offset;
                _peekCamera.transform.rotation = Quaternion.LookRotation(-offset, Vector3.up);
            }
            if (_peekCamera != null && _peekCamera.enabled != hold) _peekCamera.enabled = hold;
            _peeking = hold;
        }

        private void Update()
        {
            UpdatePeek();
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
                // Fora da visão do time: encoberto pela névoa (só um traço do relevo); visto = cor cheia.
                byte r = (byte)Mathf.Lerp(FogCover.r + c.r * FogTerrainHint, c.r, t);
                byte gg = (byte)Mathf.Lerp(FogCover.g + c.g * FogTerrainHint, c.g, t);
                byte b = (byte)Mathf.Lerp(FogCover.b + c.b * FogTerrainHint, c.b, t);
                _pixels[i] = new Color32(r, gg, b, 255);
            }
            _map.SetPixels32(_pixels);
            _map.Apply(false);
        }

        private float S => Screen.height / 720f;

        private void OnGUI()
        {
            var match = MatchManager.Instance;
            if (_map == null || Player == null || match == null || MenuController.EndScreenOpen)
            {
                PlayerControls.MinimapRect = Rect.zero;
                return;
            }

            // Posição e tamanho vêm do HUD (canto superior direito no esboço, ou onde o jogador puser em Editar HUD).
            Rect slot = HudLayout.Rect(HudElement.Minimap);
            float w = slot.width;
            float h = w * ArenaLayout.Width / ArenaLayout.Length;
            var area = new Rect(slot.x, slot.center.y - h * 0.5f, w, h);
            PlayerControls.MinimapRect = area;
            if (Event.current.type != EventType.Repaint) return;
            // Opacidade escolhida pelo jogador em Editar HUD (vale para o mapa e os pontos).
            _alpha = HudLayout.Opacity(HudElement.Minimap);

            DrawRect(new Rect(area.x - 3 * S, area.y - 3 * S, area.width + 6 * S, area.height + 6 * S), new Color(0f, 0f, 0f, 0.6f));
            DrawTinted(area, _map, Color.white);

            // Renascimentos (azul e vermelho).
            Marker(area, ArenaLayout.SpawnBlue, 9f, new Color(0.2f, 0.4f, 0.9f, 0.6f));
            Marker(area, ArenaLayout.SpawnRed, 9f, new Color(0.9f, 0.25f, 0.25f, 0.6f));
            // Acampamentos: só os que o time está vendo (o resto fica sob a névoa).
            var camps = ArenaLayout.Camps;
            var grid = _fog.Grid;
            for (int i = 0; i < camps.Length; i++)
                if (grid.IsVisibleAt(camps[i].Center.x, camps[i].Center.z)) Marker(area, camps[i].Center, 5f, Camp);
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

            if (_peeking && _peekTexture != null)
            {
                // Onde o dedo está no minimapa e, ao lado, a janela com a vista daquele ponto.
                Vector2 at = ToMinimap(area, _peekPoint);
                float m = 14f * S;
                Frame(new Rect(at.x - m * 0.5f, at.y - m * 0.5f, m, m), Color.white, 2f * S);
                float pw = PeekReferenceWidth * S, ph = pw * PeekTextureHeight / PeekTextureWidth;
                var peek = new Rect(area.x - pw - 12 * S, area.y, pw, ph);
                DrawRect(new Rect(peek.x - 3 * S, peek.y - 3 * S, peek.width + 6 * S, peek.height + 6 * S), new Color(0f, 0f, 0f, 0.7f));
                GUI.DrawTexture(peek, _peekTexture, ScaleMode.StretchToFill, false);
            }
        }

        private void Frame(Rect r, Color color, float t)
        {
            DrawRect(new Rect(r.x, r.y, r.width, t), color);
            DrawRect(new Rect(r.x, r.yMax - t, r.width, t), color);
            DrawRect(new Rect(r.x, r.y, t, r.height), color);
            DrawRect(new Rect(r.xMax - t, r.y, t, r.height), color);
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
            DrawTinted(new Rect(p.x - s * 0.5f, p.y - s * 0.5f, s, s), _dot, color);
        }

        private void Square(Rect area, Vector3 world, float size, Color color)
        {
            Vector2 p = ToMinimap(area, world);
            float s = size * S;
            DrawRect(new Rect(p.x - s * 0.5f, p.y - s * 0.5f, s, s), color);
        }

        private void DrawRect(Rect r, Color color) => DrawTinted(r, _white, color);

        private float _alpha = 1f;

        private void DrawTinted(Rect r, Texture texture, Color color)
        {
            var old = GUI.color;
            color.a *= _alpha;
            GUI.color = color;
            GUI.DrawTexture(r, texture, ScaleMode.StretchToFill);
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
