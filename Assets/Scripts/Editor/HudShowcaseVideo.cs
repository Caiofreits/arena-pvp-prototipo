using System;
using System.IO;
using System.Reflection;
using Arena.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Arena.EditorTools
{
    /// <summary>
    /// Apresentação do HUD na visão do jogador (pedido do Caio, 30/11). Grava capturas em docs/renderizacoes/hud e o
    /// vídeo docs/renderizacoes/hud/hud-jogador.mp4 (habilidades no farm e nas lutas). Deixa a janela Game em
    /// 1920 x 1080, abre a cena, entra no Play, a HudShowcase faz o roteiro e, no fim, este script sai do Play e monta
    /// o MP4 com o codificador da Unity. Precisa da janela Game (sem -batchmode):
    ///   Unity.exe -projectPath . -executeMethod Arena.EditorTools.HudShowcaseVideo.Record
    /// Pela linha de comando o editor fecha sozinho ao terminar.
    /// </summary>
    [InitializeOnLoad]
    public static class HudShowcaseVideo
    {
        private const string ScenePath = "Assets/Scenes/Prototipo1x1.unity";
        private const string QuitKey = "Arena.HudShowcaseVideo.Quit";

        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string RequestPath => Path.Combine(ProjectRoot, "Temp", "arena-hud.txt");
        private static string OutputFolder => Path.Combine(ProjectRoot, "docs", "renderizacoes", "hud");

        static HudShowcaseVideo()
        {
            EditorApplication.update += Poll;
        }

        [MenuItem("Arena/Gravar apresentação do HUD")]
        public static void RecordFromMenu() => Begin(false);

        public static void Record() => Begin(true);

        private static void Begin(bool quitWhenDone)
        {
            string work = Path.Combine(ProjectRoot, "Temp", "hud-jogador");
            Directory.CreateDirectory(work);
            string done = Path.Combine(work, HudShowcase.DoneFileName);
            if (File.Exists(done)) File.Delete(done);
            File.WriteAllText(RequestPath, work);
            SessionState.SetBool(QuitKey, quitWhenDone);
            SetGameViewSize(1920, 1080);
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPlaying = true;
        }

        private static void Poll()
        {
            if (!File.Exists(RequestPath)) return;
            string work = File.ReadAllText(RequestPath).Trim();
            if (!File.Exists(Path.Combine(work, HudShowcase.DoneFileName))) return;
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            File.Delete(RequestPath);
            Directory.CreateDirectory(OutputFolder);
            string video = Path.Combine(OutputFolder, "hud-jogador.mp4");
            int frames = SpectatorVideo.Encode(Path.Combine(work, "quadros"), video);
            Debug.Log("[Apresentação do HUD] " + frames + " quadros em " + video);
            if (SessionState.GetBool(QuitKey, false)) EditorApplication.Exit(frames > 0 ? 0 : 1);
        }

        /// <summary>
        /// Põe a janela Game numa resolução fixa (a Unity não tem API pública para isso; usa a mesma lista do menu de
        /// tamanhos da janela). Se falhar, segue com o tamanho atual da janela.
        /// </summary>
        internal static void SetGameViewSize(int width, int height)
        {
            try
            {
                var asm = typeof(Editor).Assembly;
                var sizesType = asm.GetType("UnityEditor.GameViewSizes");
                var single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                var sizes = single.GetProperty("instance").GetValue(null, null);
                var group = sizesType.GetProperty("currentGroup").GetValue(sizes, null);
                var groupType = group.GetType();
                int count = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
                var getSize = groupType.GetMethod("GetGameViewSize");
                int index = -1;
                for (int i = 0; i < count; i++)
                {
                    var size = getSize.Invoke(group, new object[] { i });
                    var t = size.GetType();
                    if ((int)t.GetProperty("width").GetValue(size, null) == width &&
                        (int)t.GetProperty("height").GetValue(size, null) == height)
                    {
                        index = i;
                        break;
                    }
                }
                if (index < 0)
                {
                    var sizeType = asm.GetType("UnityEditor.GameViewSize");
                    var kindType = asm.GetType("UnityEditor.GameViewSizeType");
                    var ctor = sizeType.GetConstructor(new[] { kindType, typeof(int), typeof(int), typeof(string) });
                    var newSize = ctor.Invoke(new[] { Enum.ToObject(kindType, 1), (object)width, height, "Arena " + width + "x" + height });
                    groupType.GetMethod("AddCustomSize").Invoke(group, new[] { newSize });
                    index = count;
                }
                var gameViewType = asm.GetType("UnityEditor.GameView");
                var gameView = EditorWindow.GetWindow(gameViewType);
                gameViewType.GetMethod("SizeSelectionCallback", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(gameView, new object[] { index, null });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Apresentação do HUD] Não deu para fixar a janela Game em " + width + "x" + height + ": " + e.Message);
            }
        }
    }
}
