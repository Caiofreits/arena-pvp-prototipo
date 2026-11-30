using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Arena.Core;
using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Vídeo de espectador de uma partida 3x3 só com bots (pedido do Caio, 29/11). Alterna a visão de espectador, de
    /// cima, mostrando o mapa inteiro sem névoa e os campeões farmando e lutando, com trechos na visão de cada campeão
    /// (câmera de jogo e névoa do time dele): primeiro uma rodada de farm com os 6 e depois uma rodada de lutas, sempre
    /// pegando quem acabou de bater em herói. Entre os trechos a partida anda 4x mais rápido, sem gravar.
    /// Cada quadro sai como JPG (1280 x 720, 30 por segundo de jogo) com a legenda já desenhada; o editor junta tudo
    /// num MP4 (Arena > Gravar vídeo de espectador 3x3, em SpectatorVideo).
    /// Só liga quando o editor deixa o pedido em Temp/arena-espectador.txt; o jogo normal não muda.
    /// </summary>
    public sealed class SpectatorDirector : MonoBehaviour
    {
        /// <summary>Visão de espectador ligada: todos os campeões aparecem, sem névoa.</summary>
        public static bool ShowAll { get; private set; }

        public const int Width = 1280, Height = 720, Fps = 30;
        private const float FastForward = 4f;
        private const float FightMemory = 4f;

        private static string RequestPath => Path.Combine(Application.dataPath, "..", "Temp", "arena-espectador.txt");
        public static string DoneFileName => "pronto.txt";

        private PrototypeBootstrap _boot;
        private ChampionData _choice;
        private string _folder, _framesFolder;
        private Camera _cam;
        private FollowCamera _follow;
        private RenderTexture _rt;
        private Texture2D _readback;
        private TextMesh _caption;
        private GameObject _captionRoot;
        private int _frame;
        private readonly StringBuilder _log = new StringBuilder();
        private readonly Dictionary<Champion, float> _lastHeroDamage = new Dictionary<Champion, float>();
        private readonly Dictionary<Champion, float> _lastFightTime = new Dictionary<Champion, float>();
        private readonly List<Champion> _all = new List<Champion>();

        /// <summary>O editor pediu o vídeo? Devolve a pasta de saída.</summary>
        public static bool Requested(out string folder)
        {
            folder = null;
#if UNITY_EDITOR
            if (!File.Exists(RequestPath)) return false;
            folder = File.ReadAllText(RequestPath).Trim();
            return folder.Length > 0 && !File.Exists(Path.Combine(folder, DoneFileName));
#else
            return false;
#endif
        }

        public void Begin(PrototypeBootstrap boot, ChampionData choice, string folder)
        {
            _boot = boot;
            _choice = choice;
            _folder = folder;
        }

        private IEnumerator Start()
        {
            _framesFolder = Path.Combine(_folder, "quadros");
            Directory.CreateDirectory(_framesFolder);
            foreach (var old in Directory.GetFiles(_framesFolder, "*.jpg")) File.Delete(old);
            yield return null;

            var player = _boot.StartMatch(_choice);
            // Ninguém joga: o "jogador" vira bot e o HUD sai (o vídeo tem a própria legenda).
            var controls = player.GetComponent<PlayerControls>();
            if (controls != null) Destroy(controls);
            var hud = FindFirstObjectByType<Hud>();
            if (hud != null) Destroy(hud.gameObject);
            player.Nickname = "Bot aliado 0";
            player.gameObject.AddComponent<SimpleBot>();

            var match = MatchManager.Instance;
            _all.AddRange(match.Champions);
            foreach (var c in _all)
            {
                _lastHeroDamage[c] = 0f;
                _lastFightTime[c] = -100f;
                TeamDisc(c);
            }

            _cam = Camera.main;
            _follow = _cam.GetComponent<FollowCamera>();
            _rt = new RenderTexture(Width, Height, 24) { name = "Vídeo de espectador", antiAliasing = 2 };
            _readback = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            _cam.targetTexture = _rt;
            _cam.nearClipPlane = 0.3f;
            BuildCaption();

            // Começo: o mapa inteiro de cima, com os dois times saindo da base.
            yield return Overview(6f, true, "Espectador · início da partida 3x3");

            // Rodada de farm: cada um dos 6 campeões por alguns segundos.
            for (int i = 0; i < _all.Count && !Ended(); i++)
            {
                yield return Advance(10f);
                var c = _all[i];
                if (c.IsDead) yield return WaitAlive(c);
                yield return Pov(c, 6f);
            }

            yield return Overview(6f, false, "Espectador · meio da partida");

            // Rodada de lutas: espera alguém bater em herói e mostra a visão dele.
            var shown = new HashSet<Champion>();
            for (int round = 0; round < _all.Count && !Ended(); round++)
            {
                Champion fighter = null;
                for (int tries = 0; tries < 24 && fighter == null && !Ended(); tries++)
                {
                    yield return Advance(2.5f);
                    fighter = BestFighter(shown);
                }
                if (Ended()) break;
                if (fighter == null) fighter = FirstNotShown(shown);
                if (fighter == null) break;
                shown.Add(fighter);
                yield return Pov(fighter, 7f);
                if (round == 2) yield return Overview(5f, false, "Espectador · lutas pelo mapa");
            }

            yield return Overview(6f, false, Ended() ? "Espectador · fim da partida" : "Espectador · placar atual");
            Finish();
        }

        private bool Ended()
        {
            var m = MatchManager.Instance;
            return m == null || m.State == null || m.State.Phase == MatchPhase.Ended;
        }

        // ---------- trechos ----------

        /// <summary>Visão de espectador: alto e de cima, sem névoa, com todo mundo à vista.</summary>
        private IEnumerator Overview(float seconds, bool wholeMap, string label)
        {
            ShowAll = true;
            FogOfWar.TurnOff();
            _follow.enabled = false;
            RenderSettings.fog = false;
            _cam.farClipPlane = 600f;
            int frames = Mathf.RoundToInt(seconds * Fps);
            for (int f = 0; f < frames; f++)
            {
                // De perto da ação (onde houve golpe em herói por último) ou o mapa todo.
                Vector3 focus = wholeMap ? Vector3.zero : ActionCenter();
                float distance = wholeMap ? 150f : 80f;
                float pitch = 62f * Mathf.Deg2Rad;
                Vector3 wanted = focus + new Vector3(0f, Mathf.Sin(pitch) * distance, -Mathf.Cos(pitch) * distance);
                _cam.transform.position = f == 0 ? wanted : Vector3.Lerp(_cam.transform.position, wanted, 0.05f);
                _cam.transform.rotation = Quaternion.Euler(62f, 0f, 0f);
                SetCaption(label + "   |   " + Score());
                yield return CaptureFrame();
            }
            RenderSettings.fog = true;
            _cam.farClipPlane = 200f;
            ShowAll = false;
        }

        /// <summary>Visão de um campeão: câmera de jogo atrás dele e a névoa do time dele.</summary>
        private IEnumerator Pov(Champion c, float seconds)
        {
            ShowAll = false;
            MatchManager.LocalTeam = c.Team;
            if (FogOfWar.Instance != null) FogOfWar.Instance.Team = c.Team;
            FogOfWar.TurnOn();
            _follow.enabled = true;
            _follow.Target = c.transform;
            FollowCamera.SnapToTarget();
            int frames = Mathf.RoundToInt(seconds * Fps);
            for (int f = 0; f < frames; f++)
            {
                if (f % 10 == 0)
                {
                    // Curta para caber na largura do vídeo: nome, time, nível, o que está fazendo e o placar.
                    string team = c.Team == 0 ? "azul" : "vermelho";
                    string what = c.IsDead ? "renascendo" : Fighting(c) ? "LUTA" : "farm";
                    SetCaption("Visão de " + ShortName(c) + " (" + team + ", nv " + c.Level + ") · " + what + "   |   " + Score());
                }
                yield return CaptureFrame();
            }
        }

        /// <summary>Anda a partida sem gravar (4x), acompanhando quem bate em herói.</summary>
        private IEnumerator Advance(float gameSeconds)
        {
            Time.captureFramerate = 0;
            Time.timeScale = FastForward;
            float until = MatchManager.MatchSeconds + gameSeconds;
            while (MatchManager.MatchSeconds < until && !Ended())
            {
                TrackFights();
                yield return null;
            }
            Time.timeScale = 1f;
        }

        private IEnumerator WaitAlive(Champion c)
        {
            for (int i = 0; i < 20 && c.IsDead && !Ended(); i++) yield return Advance(1f);
        }

        /// <summary>Um quadro do vídeo: o tempo de jogo anda 1/30 s por quadro, então o vídeo fica em velocidade real.</summary>
        private IEnumerator CaptureFrame()
        {
            Time.timeScale = 1f;
            Time.captureFramerate = Fps;
            yield return null;
            TrackFights();
            _cam.Render();
            var old = RenderTexture.active;
            RenderTexture.active = _rt;
            _readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            _readback.Apply(false);
            RenderTexture.active = old;
            File.WriteAllBytes(Path.Combine(_framesFolder, _frame.ToString("00000") + ".jpg"), _readback.EncodeToJPG(88));
            _frame++;
        }

        // ---------- quem está lutando ----------

        private void TrackFights()
        {
            float now = MatchManager.MatchSeconds;
            for (int i = 0; i < _all.Count; i++)
            {
                var c = _all[i];
                if (c == null) continue;
                if (c.DamageDealtToHeroes > _lastHeroDamage[c]) _lastFightTime[c] = now;
                _lastHeroDamage[c] = c.DamageDealtToHeroes;
            }
        }

        private bool Fighting(Champion c) => MatchManager.MatchSeconds - _lastFightTime[c] < FightMemory;

        private Champion BestFighter(HashSet<Champion> shown)
        {
            Champion best = null;
            float bestTime = float.MinValue;
            foreach (var c in _all)
            {
                if (c == null || c.IsDead || shown.Contains(c) || !Fighting(c)) continue;
                if (_lastFightTime[c] <= bestTime) continue;
                best = c;
                bestTime = _lastFightTime[c];
            }
            return best;
        }

        private Champion FirstNotShown(HashSet<Champion> shown)
        {
            foreach (var c in _all) if (c != null && !c.IsDead && !shown.Contains(c)) return c;
            return null;
        }

        /// <summary>Onde a ação está: quem bateu em herói por último, ou o meio dos campeões vivos.</summary>
        private Vector3 ActionCenter()
        {
            Champion recent = null;
            float best = float.MinValue;
            Vector3 sum = Vector3.zero;
            int alive = 0;
            foreach (var c in _all)
            {
                if (c == null || c.IsDead) continue;
                sum += c.transform.position;
                alive++;
                if (Fighting(c) && _lastFightTime[c] > best)
                {
                    best = _lastFightTime[c];
                    recent = c;
                }
            }
            if (recent != null) return recent.transform.position;
            return alive > 0 ? sum / alive : Vector3.zero;
        }

        /// <summary>Primeiro nome do campeão (antes do espaço ou da vírgula): "Thessa Sangue-Arcano" vira "Thessa".</summary>
        private static string ShortName(Champion c)
        {
            string name = c.Data.name;
            int cut = name.IndexOfAny(new[] { ' ', ',' });
            return cut > 0 ? name.Substring(0, cut) : name;
        }

        private static string Score()
        {
            var m = MatchManager.Instance;
            if (m == null || m.State == null) return "";
            int s = Mathf.CeilToInt(m.State.Elapsed);
            return "azul " + m.State.Kills(0) + " x " + m.State.Kills(1) + " vermelho · " + (s / 60) + ":" + (s % 60).ToString("00");
        }

        // ---------- visual do vídeo ----------

        /// <summary>Disco com a cor do time embaixo de cada campeão, para o espectador saber quem é de qual lado.</summary>
        private static void TeamDisc(Champion c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Cor do time (vídeo)";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(c.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            go.transform.localScale = new Vector3(1.6f, 0.005f, 1.6f);
            go.GetComponent<Renderer>().sharedMaterial =
                Prims.TransparentMaterial(c.Team == 0 ? new Color(0.25f, 0.5f, 1f, 0.55f) : new Color(1f, 0.3f, 0.25f, 0.55f));
        }

        /// <summary>Legenda presa na frente da câmera (sai gravada em cada quadro).</summary>
        private void BuildCaption()
        {
            _captionRoot = new GameObject("Legenda do vídeo");
            _captionRoot.transform.SetParent(_cam.transform, false);
            _captionRoot.transform.localPosition = new Vector3(0f, -0.255f, 1f);

            var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(back.GetComponent<Collider>());
            back.transform.SetParent(_captionRoot.transform, false);
            back.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            back.transform.localScale = new Vector3(1.09f, 0.06f, 1f);
            back.GetComponent<Renderer>().sharedMaterial = Prims.TransparentMaterial(new Color(0f, 0f, 0f, 0.55f));

            var textGo = new GameObject("Texto");
            textGo.transform.SetParent(_captionRoot.transform, false);
            _caption = textGo.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _caption.font = font;
            textGo.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            _caption.fontSize = 64;
            _caption.characterSize = 0.0036f;
            _caption.anchor = TextAnchor.MiddleCenter;
            _caption.alignment = TextAlignment.Center;
            _caption.color = Color.white;
        }

        private void SetCaption(string text)
        {
            if (_caption.text == text) return;
            _caption.text = text;
            _log.Append(_frame).Append('\t').Append(text).Append('\n');
        }

        private void Finish()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            ShowAll = false;
            _cam.targetTexture = null;
            File.WriteAllText(Path.Combine(_folder, "legendas.txt"), _log.ToString());
            File.WriteAllText(Path.Combine(_folder, DoneFileName), _frame.ToString());
            Debug.Log("[Vídeo de espectador] " + _frame + " quadros em " + _framesFolder);
        }

        private void OnDestroy()
        {
            ShowAll = false;
            if (_rt != null) _rt.Release();
        }
    }
}
