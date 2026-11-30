using System.Collections;
using System.IO;
using Arena.Core;
using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Apresentação do HUD na visão do jogador (pedido do Caio, 30/11). Numa partida 3x3, um bot joga no lugar do
    /// jogador local e o HUD aparece como no jogo. O roteiro:
    /// - Tira capturas da tela Editar HUD, do começo da partida, do placar, do chat, dos atributos com um item aberto,
    ///   da trava de mira, da visão livre e da coluna da equipe com um aliado renascendo.
    /// - Grava um vídeo mostrando as habilidades no farm de mobs e nas lutas, com uma legenda curta no alto.
    /// Os quadros são a tela do jogo com o HUD (ScreenCapture); o editor junta tudo num MP4 (HudShowcaseVideo).
    /// Só liga quando o editor deixa o pedido em Temp/arena-hud.txt; o jogo normal não muda.
    /// </summary>
    public sealed class HudShowcase : MonoBehaviour
    {
        public const int Fps = 30;
        public static string DoneFileName => "pronto.txt";
        private static string RequestPath => Path.Combine(Application.dataPath, "..", "Temp", "arena-hud.txt");

        private PrototypeBootstrap _boot;
        private ChampionData _choice;
        private string _work, _framesFolder, _shotsFolder;
        private Champion _player;
        private Hud _hud;
        private int _frame;
        private string _caption;
        private GUIStyle _captionStyle;
        private float _lastHeroDamage, _lastFightTime = -100f, _lastCastTime = -100f;
        private readonly float[] _lastCooldown = new float[3];
        private bool _allyShot, _lockShot;

        /// <summary>O editor pediu a apresentação? Devolve a pasta de trabalho (os quadros) e a das capturas.</summary>
        public static bool Requested(out string work)
        {
            work = null;
#if UNITY_EDITOR
            if (!File.Exists(RequestPath)) return false;
            work = File.ReadAllText(RequestPath).Trim();
            return work.Length > 0 && !File.Exists(Path.Combine(work, DoneFileName));
#else
            return false;
#endif
        }

        public void Begin(PrototypeBootstrap boot, ChampionData choice, string work)
        {
            _boot = boot;
            _choice = choice;
            _work = work;
        }

        private IEnumerator Start()
        {
            _framesFolder = Path.Combine(_work, "quadros");
            _shotsFolder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "renderizacoes", "hud"));
            Directory.CreateDirectory(_framesFolder);
            Directory.CreateDirectory(_shotsFolder);
            foreach (var old in Directory.GetFiles(_framesFolder, "*.jpg")) File.Delete(old);

            // Tela Editar HUD (menu, fora da partida) com o layout padrão.
            HudLayout.ResetToDefault();
            HudEditor.Open();
            HudLayout.ResetToDefault();
            for (int i = 0; i < 3; i++) yield return null;
            yield return Shot("01-editar-hud");
            HudLayout.Revert();
            HudLayout.Editing = false;
            yield return null;

            _player = _boot.StartMatch(_choice);
            _player.Nickname = "Jogador";
            PlayerControls.ShowcaseMode = true;
            _player.gameObject.AddComponent<SimpleBot>();
            _hud = FindFirstObjectByType<Hud>();

            yield return Advance(6f);
            yield return Shot("02-partida-inicio");
            _hud.ShowcasePanels(true, false, false, false);
            yield return Shot("03-placar");
            _hud.ShowcasePanels(false, true, false, false);
            yield return Shot("04-chat");
            _hud.ShowcasePanels(false, false, false, false);

            // Vídeo, parte 1: farm (habilidades nos mobs).
            yield return WaitFor(Farming, 90f);
            yield return Record(14f, "Farm: Hab 1, Hab 2 e ataque básico nos mobs");

            // Vídeo, parte 2: luta (trava no inimigo, habilidades e especial).
            yield return WaitFor(Fighting, 240f);
            LockNearestEnemy();
            yield return Record(7f, "Luta: tocar no inimigo trava a mira (anel vermelho)");
            yield return Record(9f, "Luta: habilidades e especial no alvo travado");

            // Parte 3: mais farm e mais uma luta, se acontecer.
            yield return WaitFor(Farming, 60f);
            yield return Record(10f, "Farm: botão apagado = habilidade em recarga");
            yield return WaitFor(Fighting, 240f);
            if (Fighting())
            {
                LockNearestEnemy();
                yield return Record(12f, "Outra luta, com a trava de mira");
            }
            // A captura da trava só vale com o jogador vivo e o anel no alvo; se ainda não saiu, tenta mais uma luta.
            if (!_lockShot)
            {
                yield return WaitFor(Fighting, 180f);
                if (Fighting())
                {
                    LockNearestEnemy();
                    yield return Record(8f, "Luta: anel vermelho no alvo travado");
                }
            }

            // Mais capturas: atributos e item aberto, visão livre.
            _hud.ShowcasePanels(false, false, true, false);
            yield return Shot("06-atributos");
            _hud.ShowcasePanels(false, false, false, true);
            yield return Shot("07-item-aberto");
            _hud.ShowcasePanels(false, false, false, false);
            FollowCamera.SetFreeLook(true);
            for (int i = 0; i < 20; i++)
            {
                FollowCamera.Pan(new Vector2(-25f, 12f));
                yield return null;
            }
            yield return Shot("08-visao-livre");
            FollowCamera.SetFreeLook(false);
            if (!_allyShot) yield return WaitFor(AllyDead, 60f);
            if (AllyDead()) yield return AllyShot();

            Finish();
        }

        // ---------- situações ----------

        private bool Ended()
        {
            var m = MatchManager.Instance;
            return m == null || m.State == null || m.State.Phase == MatchPhase.Ended;
        }

        private bool Fighting() => !_player.IsDead && MatchManager.MatchSeconds - _lastFightTime < 3f;

        private bool Farming() => !_player.IsDead && !Fighting() && MatchManager.MatchSeconds - _lastCastTime < 1.5f;

        private bool AllyDead()
        {
            var match = MatchManager.Instance;
            if (match == null) return false;
            foreach (var c in match.Champions)
                if (c != _player && c.Team == _player.Team && c.IsDead && c.RespawnTimeLeft > 2f) return true;
            return false;
        }

        private void Track()
        {
            float now = MatchManager.MatchSeconds;
            if (_player.DamageDealtToHeroes > _lastHeroDamage) _lastFightTime = now;
            _lastHeroDamage = _player.DamageDealtToHeroes;
            for (int s = 0; s < 3; s++)
            {
                if (_player.CooldownLeft[s] > _lastCooldown[s] + 0.5f) _lastCastTime = now;
                _lastCooldown[s] = _player.CooldownLeft[s];
            }
        }

        private void LockNearestEnemy()
        {
            var match = MatchManager.Instance;
            Champion best = null;
            float bestDistance = TargetLockRules.MaxDistance;
            foreach (var c in match.Champions)
            {
                if (c.Team == _player.Team || c.IsDead || !VisionSystem.IsVisibleTo(_player.Team, c)) continue;
                float d = Combat.FlatDistance(c.transform.position, _player.transform.position);
                if (d > bestDistance) continue;
                best = c;
                bestDistance = d;
            }
            if (best != null) _player.SetLockedTarget(best);
        }

        // ---------- tempo ----------

        /// <summary>Anda a partida 4x sem gravar até a situação aparecer (ou o limite de tempo de jogo).</summary>
        private IEnumerator WaitFor(System.Func<bool> condition, float maxGameSeconds)
        {
            Time.captureFramerate = 0;
            Time.timeScale = 4f;
            float until = MatchManager.MatchSeconds + maxGameSeconds;
            while (MatchManager.MatchSeconds < until && !Ended())
            {
                Track();
                if (!_allyShot && AllyDead())
                {
                    Time.timeScale = 1f;
                    yield return AllyShot();
                    Time.timeScale = 4f;
                }
                if (condition()) break;
                yield return null;
            }
            Time.timeScale = 1f;
        }

        private IEnumerator Advance(float gameSeconds)
        {
            Time.timeScale = 4f;
            float until = MatchManager.MatchSeconds + gameSeconds;
            while (MatchManager.MatchSeconds < until && !Ended())
            {
                Track();
                yield return null;
            }
            Time.timeScale = 1f;
        }

        private IEnumerator AllyShot()
        {
            _allyShot = true;
            yield return Shot("09-aliado-renascendo");
        }

        // ---------- captura ----------

        /// <summary>Grava um trecho do vídeo em velocidade real (o tempo de jogo anda 1/30 s por quadro).</summary>
        private IEnumerator Record(float seconds, string caption)
        {
            if (Ended()) yield break;
            _caption = caption;
            Time.timeScale = 1f;
            Time.captureFramerate = Fps;
            int frames = Mathf.RoundToInt(seconds * Fps);
            for (int f = 0; f < frames && !Ended(); f++)
            {
                yield return new WaitForEndOfFrame();
                Track();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(_framesFolder, _frame.ToString("00000") + ".jpg"), tex.EncodeToJPG(88));
                // Capturas que dependem do momento saem do próprio quadro do vídeo (sem a legenda não dá; fica com ela).
                if (!_lockShot && f > Fps && !_player.IsDead && _player.LockedTarget != null)
                {
                    _lockShot = true;
                    File.WriteAllBytes(Path.Combine(_shotsFolder, "05-trava-de-mira.png"), tex.EncodeToPNG());
                }
                if (!_allyShot && AllyDead())
                {
                    _allyShot = true;
                    File.WriteAllBytes(Path.Combine(_shotsFolder, "09-aliado-renascendo.png"), tex.EncodeToPNG());
                }
                Destroy(tex);
                _frame++;
            }
            Time.captureFramerate = 0;
            _caption = null;
        }

        /// <summary>Uma captura em PNG da tela com o HUD, em docs/renderizacoes/hud.</summary>
        private IEnumerator Shot(string name)
        {
            Time.timeScale = 1f;
            yield return null;
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(_shotsFolder, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        /// <summary>Legenda curta no alto da tela, só durante os trechos do vídeo.</summary>
        private void OnGUI()
        {
            if (string.IsNullOrEmpty(_caption)) return;
            GUI.depth = -10; // por cima do HUD
            float s = Screen.height / 720f;
            if (_captionStyle == null)
            {
                _captionStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(16 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                };
                _captionStyle.normal.textColor = new Color(1f, 0.9f, 0.5f);
            }
            // Embaixo, acima da barra de itens: no alto ela cobria os botões de voz e chat.
            var r = new Rect(Screen.width / 2f - 250 * s, Screen.height - 176 * s, 500 * s, 30 * s);
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(r, _caption, _captionStyle);
        }

        private void Finish()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            PlayerControls.ShowcaseMode = false;
            File.WriteAllText(Path.Combine(_work, DoneFileName), _frame.ToString());
            Debug.Log("[Apresentação do HUD] " + _frame + " quadros em " + _framesFolder);
        }

        private void OnDestroy() => PlayerControls.ShowcaseMode = false;
    }
}
