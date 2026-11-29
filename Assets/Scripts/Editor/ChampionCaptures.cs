using System.Collections.Generic;
using System.IO;
using Arena.Core.Data;
using Arena.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Arena.EditorTools
{
    /// <summary>
    /// Fotografa o modelo 3D de cada personagem (o mesmo que o jogo monta a partir do "model" do JSON) e salva em
    /// docs/renderizacoes/personagens: uma imagem por personagem na pasta da classe (berserker, assassino, mago, mistos),
    /// com vista de frente e de três quartos, e o elenco inteiro de frente em elenco.jpg.
    /// Funciona no editor (menu Arena) e em modo batch, sem -nographics:
    ///   Unity.exe -batchmode -projectPath . -executeMethod Arena.EditorTools.ChampionCaptures.CaptureAll -quit
    /// </summary>
    public static class ChampionCaptures
    {
        private static readonly Color Background = new Color(0.118f, 0.106f, 0.15f);

        [MenuItem("Arena/Gerar capturas dos personagens")]
        public static void CaptureAll()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "renderizacoes", "personagens"));
            Directory.CreateDirectory(root);
            var files = LoadChampionFiles();

            foreach (var file in files)
            {
                var data = file.champion;
                Camera cam = NewStage();
                float h = data.model != null && data.model.height > 0.5f ? data.model.height : 2f;

                // Frente à esquerda e três quartos à direita, como na prévia original.
                Place(data, new Vector3(-0.85f, 0f, 0f), 180f);
                Place(data, new Vector3(0.85f, 0f, 0f), 215f);
                Label(data.name, new Vector3(0f, 2.62f, 0f), 0.028f);
                Label(ClassText(data), new Vector3(0f, 2.42f, 0f), 0.018f);

                string folder = Path.Combine(root, ClassFolder(data));
                Directory.CreateDirectory(folder);
                Shot(cam, new Vector3(0f, 1.5f, -6.4f), new Vector3(0f, 1.3f, 0f), 34f, 1200, 900,
                    Path.Combine(folder, data.id + ".jpg"));
                Debug.Log("Captura do personagem " + data.name + " (altura " + h + ")");
            }

            // Elenco inteiro de frente: 6 colunas por 5 linhas, na ordem da tela de escolha.
            {
                Camera cam = NewStage();
                const int columns = 6;
                const float dx = 2.3f, dy = 3.0f;
                for (int i = 0; i < files.Count; i++)
                {
                    int col = i % columns, row = i / columns;
                    var pos = new Vector3((col - (columns - 1) * 0.5f) * dx, -row * dy, 0f);
                    Place(files[i].champion, pos, 180f);
                    Label(ShortName(files[i].champion.name), pos + new Vector3(0f, 2.45f, 0f), 0.026f);
                }
                int rows = (files.Count + columns - 1) / columns;
                float centerY = -(rows - 1) * dy * 0.5f + 1.2f;
                cam.orthographic = true;
                cam.orthographicSize = rows * dy * 0.5f + 0.15f;
                Shot(cam, new Vector3(0f, centerY, -20f), new Vector3(0f, centerY, 0f), 30f, 1800, 1500, Path.Combine(root, "elenco.jpg"));
            }
            Debug.Log("Capturas de " + files.Count + " personagens salvas em " + root);
        }

        private static List<ChampionFile> LoadChampionFiles()
        {
            string folder = Path.Combine(Application.dataPath, "Resources", "Conteudo", "Personagens");
            var list = new List<ChampionFile>();
            foreach (var path in Directory.GetFiles(folder, "*.json"))
            {
                var file = JsonUtility.FromJson<ChampionFile>(File.ReadAllText(path));
                if (file != null && file.champion != null && !string.IsNullOrEmpty(file.champion.id)) list.Add(file);
            }
            list.Sort((a, b) => a.order.CompareTo(b.order));
            return list;
        }

        private static string ClassFolder(ChampionData data)
        {
            if (!string.IsNullOrEmpty(data.secondaryClass)) return "mistos";
            return (data.championClass ?? "outros").ToLowerInvariant();
        }

        private static string ClassText(ChampionData data) =>
            string.IsNullOrEmpty(data.secondaryClass) ? data.championClass : data.championClass + " / " + data.secondaryClass;

        /// <summary>Só o primeiro nome com o apelido curto, para caber na folha do elenco.</summary>
        private static string ShortName(string name)
        {
            int comma = name.IndexOf(',');
            return comma > 0 ? name.Substring(0, comma) : name;
        }

        private static Camera NewStage()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Câmera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;

            var sun = new GameObject("Luz principal").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
            RenderSettings.sun = sun;
            var fill = new GameObject("Luz de preenchimento").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.6f;
            fill.color = new Color(0.75f, 0.8f, 1f);
            fill.transform.rotation = Quaternion.Euler(20f, 230f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.62f, 0.68f);
            return cam;
        }

        private static void Place(ChampionData data, Vector3 position, float yaw)
        {
            var holder = new GameObject(data.id).transform;
            holder.position = position;
            holder.rotation = Quaternion.Euler(0f, yaw, 0f);
            ChampionModel.Build(data, holder);
        }

        private static void Label(string text, Vector3 position, float size)
        {
            var go = new GameObject("Legenda");
            go.transform.position = position;
            go.transform.rotation = Quaternion.identity;
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.fontSize = 64;
            mesh.characterSize = size;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = new Color(0.92f, 0.9f, 0.86f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
        }

        private static void Shot(Camera cam, Vector3 position, Vector3 lookAt, float fov, int width, int height, string path)
        {
            cam.transform.position = position;
            cam.transform.rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
            cam.fieldOfView = fov;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();

            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            cam.targetTexture = null;

            File.WriteAllBytes(path, tex.EncodeToJPG(90));
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}
