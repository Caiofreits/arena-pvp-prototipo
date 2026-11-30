using System.IO;
using Arena.Game;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Arena.EditorTools
{
    /// <summary>
    /// Grava o vídeo de espectador de uma partida 3x3 só com bots (pedido do Caio, 29/11) em
    /// docs/renderizacoes/videos/espectador-3x3.mp4. Abre a cena do protótipo, entra no Play, o SpectatorDirector
    /// grava os quadros (visão de cima e visão de cada campeão, com legenda) e, no fim, este script sai do Play e junta
    /// os quadros num MP4 H.264 com o codificador da própria Unity (sem programa externo).
    /// Pelo menu Arena ou pela linha de comando, sem -batchmode de preferência (precisa de placa de vídeo):
    ///   Unity.exe -projectPath . -executeMethod Arena.EditorTools.SpectatorVideo.Record
    /// Pela linha de comando o editor fecha sozinho ao terminar.
    /// </summary>
    [InitializeOnLoad]
    public static class SpectatorVideo
    {
        private const string ScenePath = "Assets/Scenes/Prototipo1x1.unity";
        private const string QuitKey = "Arena.SpectatorVideo.Quit";

        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string RequestPath => Path.Combine(ProjectRoot, "Temp", "arena-espectador.txt");
        private static string OutputFolder => Path.Combine(ProjectRoot, "docs", "renderizacoes", "videos");

        static SpectatorVideo()
        {
            EditorApplication.update += Poll;
        }

        [MenuItem("Arena/Gravar vídeo de espectador 3x3")]
        public static void RecordFromMenu() => Begin(false);

        /// <summary>Linha de comando: grava e fecha o editor no fim.</summary>
        public static void Record() => Begin(true);

        private static void Begin(bool quitWhenDone)
        {
            // Os quadros ficam em Temp (fora do git); só o MP4 e as legendas vão para docs/renderizacoes/videos.
            string work = Path.Combine(ProjectRoot, "Temp", "espectador-3x3");
            Directory.CreateDirectory(work);
            string done = Path.Combine(work, SpectatorDirector.DoneFileName);
            if (File.Exists(done)) File.Delete(done);
            Directory.CreateDirectory(Path.GetDirectoryName(RequestPath));
            File.WriteAllText(RequestPath, work);
            SessionState.SetBool(QuitKey, quitWhenDone);
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPlaying = true;
        }

        /// <summary>Roda a cada ciclo do editor (sobrevive à recarga de scripts do Play): para o Play e monta o vídeo.</summary>
        private static void Poll()
        {
            if (!File.Exists(RequestPath)) return;
            string work = File.ReadAllText(RequestPath).Trim();
            string done = Path.Combine(work, SpectatorDirector.DoneFileName);
            if (!File.Exists(done)) return;
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            File.Delete(RequestPath);
            string video = Path.Combine(OutputFolder, "espectador-3x3.mp4");
            Directory.CreateDirectory(OutputFolder);
            int frames = Encode(Path.Combine(work, "quadros"), video);
            string captions = Path.Combine(work, "legendas.txt");
            if (File.Exists(captions)) File.Copy(captions, Path.Combine(OutputFolder, "espectador-3x3-legendas.txt"), true);
            Debug.Log("[Vídeo de espectador] " + frames + " quadros em " + video);
            if (SessionState.GetBool(QuitKey, false)) EditorApplication.Exit(frames > 0 ? 0 : 1);
        }

        /// <summary>Junta os JPG da pasta (em ordem) num MP4 H.264 de 30 quadros por segundo, do tamanho do primeiro quadro.</summary>
        public static int Encode(string framesFolder, string video)
        {
            var files = Directory.Exists(framesFolder) ? Directory.GetFiles(framesFolder, "*.jpg") : new string[0];
            System.Array.Sort(files, System.StringComparer.Ordinal);
            if (files.Length == 0)
            {
                Debug.LogError("[Vídeo de espectador] Nenhum quadro em " + framesFolder);
                return 0;
            }
            var loaded = new Texture2D(2, 2, TextureFormat.RGB24, false);
            loaded.LoadImage(File.ReadAllBytes(files[0]));
            // O codificador pede largura e altura pares.
            int width = loaded.width & ~1, height = loaded.height & ~1;
            var attributes = new VideoTrackAttributes
            {
                frameRate = new MediaRational(SpectatorDirector.Fps),
                width = (uint)width,
                height = (uint)height,
                includeAlpha = false,
                bitRateMode = VideoBitrateMode.Medium,
            };
            var frame = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                if (File.Exists(video)) File.Delete(video);
                using (var encoder = new MediaEncoder(video, attributes))
                {
                    for (int i = 0; i < files.Length; i++)
                    {
                        if (i % 300 == 0) EditorUtility.DisplayProgressBar("Vídeo de espectador", "Montando o MP4", (float)i / files.Length);
                        loaded.LoadImage(File.ReadAllBytes(files[i]));
                        if (loaded.width == width && loaded.height == height) frame.SetPixels32(loaded.GetPixels32());
                        else frame.SetPixels(loaded.GetPixels(0, 0, width, height));
                        frame.Apply(false);
                        encoder.AddFrame(frame);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                Object.DestroyImmediate(loaded);
                Object.DestroyImmediate(frame);
            }
            return files.Length;
        }
    }
}
