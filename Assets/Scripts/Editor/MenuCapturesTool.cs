using System.IO;
using Arena.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Arena.EditorTools
{
    /// <summary>
    /// Capturas das telas fora da partida (tela inicial, modo, grupo, sala, voto, seleção, campeões, apresentação,
    /// perfil, ranking, configurações, amigos, carregamento e fim de partida) em docs/renderizacoes/telas, a 1920 x 1080.
    /// Usa uma conta de exemplo só na memória (<see cref="MenuCaptures"/>). Precisa da janela Game (sem -batchmode):
    ///   Unity.exe -projectPath . -executeMethod Arena.EditorTools.MenuCapturesTool.Capture
    /// Pela linha de comando o editor fecha sozinho ao terminar.
    /// </summary>
    [InitializeOnLoad]
    public static class MenuCapturesTool
    {
        private const string ScenePath = "Assets/Scenes/Prototipo1x1.unity";
        private const string QuitKey = "Arena.MenuCapturesTool.Quit";

        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string RequestPath => Path.Combine(ProjectRoot, "Temp", "arena-telas.txt");
        private static string OutputFolder => Path.Combine(ProjectRoot, "docs", "renderizacoes", "telas");

        static MenuCapturesTool()
        {
            EditorApplication.update += Poll;
        }

        [MenuItem("Arena/Capturar telas fora da partida")]
        public static void CaptureFromMenu() => Begin(false);

        public static void Capture() => Begin(true);

        private static void Begin(bool quitWhenDone)
        {
            Directory.CreateDirectory(OutputFolder);
            string done = Path.Combine(OutputFolder, MenuCaptures.DoneFileName);
            if (File.Exists(done)) File.Delete(done);
            Directory.CreateDirectory(Path.GetDirectoryName(RequestPath));
            File.WriteAllText(RequestPath, OutputFolder);
            SessionState.SetBool(QuitKey, quitWhenDone);
            HudShowcaseVideo.SetGameViewSize(1920, 1080);
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPlaying = true;
        }

        private static void Poll()
        {
            if (!File.Exists(RequestPath)) return;
            string folder = File.ReadAllText(RequestPath).Trim();
            string done = Path.Combine(folder, MenuCaptures.DoneFileName);
            if (!File.Exists(done)) return;
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(RequestPath);
            File.Delete(done);
            Debug.Log("[Telas fora da partida] capturas em " + folder);
            if (SessionState.GetBool(QuitKey, false)) EditorApplication.Exit(0);
        }
    }
}
