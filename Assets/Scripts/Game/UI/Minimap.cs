using System.Collections.Generic;
using Arena.Core;
using UnityEngine;
using UnityEngine.UI;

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
    /// sem alocação por quadro. Desenhado em Canvas (uGUI) dentro do HUD, sem OnGUI (30/11).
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
        private FogOfWar _fog;
        private float _timer;
        private Camera _peekCamera;
        private RenderTexture _peekTexture;
        private Vector3 _peekPoint;
        private bool _peeking;

        private void Awake()
        {
            _dot = MakeDot(32);
        }

        private void OnDestroy()
        {
            if (_map != null) Destroy(_map);
            if (_dotSprite != null) Destroy(_dotSprite);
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

        // ---------- desenho em Canvas (uGUI) ----------
        // Antes era OnGUI (várias passadas por quadro). Agora as peças são montadas uma vez dentro do HUD; a cada quadro
        // só os pontos que mudaram de lugar ou de cor são mexidos, num Canvas próprio para não refazer o resto do HUD.

        private sealed class Dot
        {
            public Image Image;
            public Vector2 Position = new Vector2(float.NaN, 0f);
            public float Size;
            public Color Color;
            public bool Round;
        }

        private RectTransform _root;
        private CanvasGroup _group;
        private Image _frame;
        private RawImage _mapImage;
        private RectTransform _dotLayer;
        private readonly List<Dot> _dots = new List<Dot>(32);
        private int _dotsUsed;
        private Sprite _dotSprite;
        private readonly Image[] _peekFrame = new Image[4];
        private Image _peekBack;
        private RawImage _peekImage;
        private Rect _area;
        private int _layoutVersion = -1, _layoutWidth, _layoutHeight;
        private bool _shown = true;

        private void EnsureUi()
        {
            if (_root != null) return;
            var hud = GetComponent<Hud>();
            RectTransform parent = hud != null ? hud.MinimapLayer : null;
            if (parent == null)
            {
                // Sem HUD (ferramentas de captura): Canvas próprio por cima da tela.
                var canvasGo = new GameObject("Minimapa (Canvas)");
                canvasGo.transform.SetParent(transform, false);
                var canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 6;
                parent = (RectTransform)canvasGo.transform;
            }
            _root = MenuKit.Node(parent, "Minimapa");
            _root.gameObject.AddComponent<Canvas>();
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _frame = MenuKit.Box(_root, new Color(0f, 0f, 0f, 0.6f), "Moldura");
            _mapImage = MenuKit.Raw(_root, null, "Mapa");
            MenuKit.Stretch(_mapImage, 0, 0, 0, 0);
            _dotLayer = MenuKit.Stretch(MenuKit.Node(_root, "Pontos"), 0, 0, 0, 0);
            for (int i = 0; i < _peekFrame.Length; i++)
            {
                _peekFrame[i] = MenuKit.Box(_root, Color.white, "Espiando aqui");
                _peekFrame[i].gameObject.SetActive(false);
            }
            _peekBack = MenuKit.Box(_root, new Color(0f, 0f, 0f, 0.7f), "Janela de espiar");
            _peekImage = MenuKit.Raw(_peekBack.transform, null, "Vista");
            _peekBack.gameObject.SetActive(false);
            _dotSprite = Sprite.Create(_dot, new Rect(0, 0, _dot.width, _dot.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private void LateUpdate()
        {
            var match = MatchManager.Instance;
            bool show = _map != null && Player != null && match != null && !MenuController.EndScreenOpen;
            if (!show)
            {
                PlayerControls.MinimapRect = Rect.zero;
                if (_root != null && _shown)
                {
                    _shown = false;
                    _root.gameObject.SetActive(false);
                }
                return;
            }
            EnsureUi();
            if (!_shown)
            {
                _shown = true;
                _root.gameObject.SetActive(true);
            }
            if (_layoutVersion != HudLayout.Version || _layoutWidth != Screen.width || _layoutHeight != Screen.height) Layout();
            PlayerControls.MinimapRect = _area;
            if (_mapImage.texture != _map) _mapImage.texture = _map;

            _dotsUsed = 0;
            // Renascimentos (azul e vermelho).
            Marker(ArenaLayout.SpawnBlue, 9f, new Color(0.2f, 0.4f, 0.9f, 0.6f), true);
            Marker(ArenaLayout.SpawnRed, 9f, new Color(0.9f, 0.25f, 0.25f, 0.6f), true);
            // Acampamentos: só os que o time está vendo (o resto fica sob a névoa).
            var camps = ArenaLayout.Camps;
            var grid = _fog.Grid;
            for (int i = 0; i < camps.Length; i++)
                if (grid.IsVisibleAt(camps[i].Center.x, camps[i].Center.z)) Marker(camps[i].Center, 5f, Camp, true);
            // Lojas: todas aparecem; as míticas em destaque.
            var commons = ArenaLayout.CommonShops;
            for (int i = 0; i < commons.Length; i++) Marker(commons[i], 6f, Common, false);
            var mythics = ArenaLayout.MythicShops;
            for (int i = 0; i < mythics.Length; i++)
            {
                Marker(mythics[i], 11f, Color.black, false);
                Marker(mythics[i], 9f, Mythic, false);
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
                if (c == Player) Marker(c.transform.position, size + 4f, Color.white, true);
                Marker(c.transform.position, size, ally ? Ally : Enemy, true);
            }
            for (int i = _dotsUsed; i < _dots.Count; i++)
            {
                var img = _dots[i].Image;
                if (img.gameObject.activeSelf) img.gameObject.SetActive(false);
            }
            UpdatePeekWindow();
        }

        /// <summary>Posição e tamanho vêm do HUD (canto superior direito no esboço, ou onde o jogador puser em Editar HUD).</summary>
        private void Layout()
        {
            _layoutVersion = HudLayout.Version;
            _layoutWidth = Screen.width;
            _layoutHeight = Screen.height;
            float s = S;
            Rect slot = HudLayout.Rect(HudElement.Minimap);
            float w = slot.width;
            float h = w * ArenaLayout.Width / ArenaLayout.Length;
            _area = new Rect(slot.x, slot.center.y - h * 0.5f, w, h);
            Put(_root, _area.x, _area.y, w, h);
            Put(_frame, -3 * s, -3 * s, w + 6 * s, h + 6 * s);
            // Opacidade escolhida pelo jogador em Editar HUD (vale para o mapa e os pontos).
            _group.alpha = HudLayout.Opacity(HudElement.Minimap);
            float pw = PeekReferenceWidth * s, ph = pw * PeekTextureHeight / PeekTextureWidth;
            Put(_peekBack, -pw - 12 * s - 3 * s, -3 * s, pw + 6 * s, ph + 6 * s);
            Put(_peekImage, 3 * s, 3 * s, pw, ph);
            for (int i = 0; i < _dots.Count; i++) _dots[i].Position.x = float.NaN;
        }

        private void UpdatePeekWindow()
        {
            bool peek = _peeking && _peekTexture != null;
            if (_peekBack.gameObject.activeSelf != peek) _peekBack.gameObject.SetActive(peek);
            for (int i = 0; i < _peekFrame.Length; i++)
                if (_peekFrame[i].gameObject.activeSelf != peek) _peekFrame[i].gameObject.SetActive(peek);
            if (!peek) return;
            if (_peekImage.texture != _peekTexture) _peekImage.texture = _peekTexture;
            // Onde o dedo está no minimapa (quadrado vazado) e, ao lado, a janela com a vista daquele ponto.
            Vector2 at = ToLocal(_peekPoint);
            float s = S, m = 14f * s, t = 2f * s;
            float x = at.x - m * 0.5f, y = at.y - m * 0.5f;
            Put(_peekFrame[0], x, y, m, t);
            Put(_peekFrame[1], x, y + m - t, m, t);
            Put(_peekFrame[2], x, y, t, m);
            Put(_peekFrame[3], x + m - t, y, t, m);
        }

        /// <summary>Ponto do mundo em pixels dentro do minimapa (origem em cima à esquerda).</summary>
        private Vector2 ToLocal(Vector3 world)
        {
            float u = (world.x + ArenaLayout.Length * 0.5f) / ArenaLayout.Length;
            float v = (world.z + ArenaLayout.Width * 0.5f) / ArenaLayout.Width;
            return new Vector2(u * _area.width, (1f - v) * _area.height);
        }

        /// <summary>Ponto (redondo) ou quadrado (lojas) no mapa; só mexe na peça se algo mudou.</summary>
        private void Marker(Vector3 world, float size, Color color, bool round)
        {
            if (_dotsUsed == _dots.Count)
            {
                var img = MenuKit.Box(_dotLayer, color, "Ponto");
                _dots.Add(new Dot { Image = img });
            }
            var d = _dots[_dotsUsed++];
            if (!d.Image.gameObject.activeSelf) d.Image.gameObject.SetActive(true);
            Vector2 p = ToLocal(world);
            float px = size * S;
            if (p != d.Position || px != d.Size)
            {
                d.Position = p;
                d.Size = px;
                Put(d.Image, p.x - px * 0.5f, p.y - px * 0.5f, px, px);
            }
            if (color != d.Color) d.Image.color = d.Color = color;
            if (round != d.Round || d.Image.sprite == null && round)
            {
                d.Round = round;
                d.Image.sprite = round ? _dotSprite : null;
                d.Image.type = Image.Type.Simple;
            }
        }

        private static void Put(Component c, float x, float y, float w, float h)
        {
            var rt = (RectTransform)c.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Círculo branco com borda suave, usado para os pontos (tingido pela cor da Image).</summary>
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
