using System.IO;
using System.Reflection;
using Arena.Core.Mobs;
using Arena.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Arena.EditorTools
{
    /// <summary>
    /// Tira fotos de cada mapa (visão geral e visão da câmera de jogo) e salva em docs/renderizacoes como JPG (mapas/<mapa>/ e mobs/<mapa>.jpg).
    /// Funciona no editor (menu Arena) e em modo batch, sem -nographics:
    ///   Unity.exe -batchmode -projectPath . -executeMethod Arena.EditorTools.MapCaptures.CaptureAll -quit
    /// Monta o mapa numa cena vazia temporária, igual ao jogo (mesmo ArenaMapBuilder), com dois bonecos para escala.
    /// </summary>
    public static class MapCaptures
    {
        private const int Width = 1600;
        private const int Height = 900;

        /// <summary>Pasta de um mapa dentro de docs/renderizacoes/mapas (criada se não existir).</summary>
        private static string MapFolder(string root, string mapId)
        {
            string folder = Path.Combine(root, "mapas", mapId);
            Directory.CreateDirectory(folder);
            return folder;
        }

        [MenuItem("Arena/Gerar capturas dos mapas")]
        public static void CaptureAll()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "renderizacoes"));
            string mobsFolder = Path.Combine(root, "mobs");
            Directory.CreateDirectory(mobsFolder);

            // Trocar de perfil não vale dentro de uma única chamada em modo batch (o URP só recria o pipeline
            // no próximo ciclo do editor). Então o perfil Alto é imitado ligando sombra e MSAA no perfil ativo,
            // e tudo volta ao que era no fim.
            var active = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            bool oldShadows = active != null && active.supportsMainLightShadows;
            int oldMsaa = active != null ? active.msaaSampleCount : 1;

            try
            {
                foreach (var theme in MapThemes.All)
                {
                    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                    var cam = camGo.AddComponent<Camera>();
                    cam.fieldOfView = 60f;
                    cam.nearClipPlane = 0.3f;
                    cam.farClipPlane = 400f;
                    var sun = new GameObject("Sol").AddComponent<Light>();
                    sun.type = LightType.Directional;
                    RenderSettings.sun = sun;

                    var world = new GameObject("Mundo").transform;
                    ArenaMapBuilder.Build(theme, world);
                    sun.shadows = LightShadows.Hard; // só aparece no perfil Alto (o Leve não tem sombra)
                    Dummy(new Vector3(-14f, 0f, -4.5f), new Color(0.25f, 0.45f, 1f));
                    Dummy(new Vector3(-11.5f, 0f, -3f), new Color(1f, 0.3f, 0.25f));
                    Dummy(new Vector3(2.5f, 0f, -2f), new Color(0.25f, 0.45f, 1f));

                    SetHigh(active, true);
                    Shot(cam, new Vector3(0f, 44f, -36f), new Vector3(0f, 0f, -2f), 50f, Path.Combine(MapFolder(root, theme.Id), "geral.jpg"));
                    Shot(cam, new Vector3(-13f, 0f, -3f) + new Vector3(0f, 17f, -10.5f), new Vector3(-13f, 0f, -3f) + Vector3.up, 60f,
                        Path.Combine(MapFolder(root, theme.Id), "jogo.jpg"));
                    Shot(cam, new Vector3(0f, 0f, 1f) + new Vector3(0f, 17f, -10.5f), new Vector3(0f, 0f, 1f) + Vector3.up, 60f,
                        Path.Combine(MapFolder(root, theme.Id), "centro.jpg"));
                    SetHigh(active, false);
                    Shot(cam, new Vector3(-13f, 0f, -3f) + new Vector3(0f, 17f, -10.5f), new Vector3(-13f, 0f, -3f) + Vector3.up, 60f,
                        Path.Combine(MapFolder(root, theme.Id), "jogo-leve.jpg"));

                    // Os 4 mobs do mapa lado a lado (combatente, conjurador, elite, chefe), perto do centro, ao sul.
                    MobCatalog.CurrentMap = theme.Id;
                    var roles = new[] { MobRole.Combatente, MobRole.Conjurador, MobRole.Elite, MobRole.Chefe };
                    float[] xs = { -5.2f, -2.8f, 0f, 4f };
                    for (int i = 0; i < roles.Length; i++)
                    {
                        var rig = MobModel.Build(MobCatalog.Species(roles[i]), world, 1f);
                        if (rig == null) continue;
                        rig.transform.position = new Vector3(xs[i], 0f, -7.5f);
                        rig.transform.rotation = Quaternion.Euler(0f, 200f, 0f);
                    }
                    SetHigh(active, true);
                    Shot(cam, new Vector3(-0.5f, 5.5f, -16.5f), new Vector3(-0.5f, 1.4f, -7.5f), 50f, Path.Combine(mobsFolder, theme.Id + ".jpg"));
                    SetHigh(active, false);
                    Debug.Log("Capturas do mapa " + theme.Name + " salvas em " + root);
                }
            }
            finally
            {
                if (active != null)
                {
                    SetShadows(active, oldShadows);
                    active.msaaSampleCount = oldMsaa;
                }
            }
        }

        private static void SetHigh(UniversalRenderPipelineAsset asset, bool high)
        {
            if (asset == null) return;
            SetShadows(asset, high);
            asset.msaaSampleCount = high ? 2 : 1;
        }

        /// <summary>O setter de sombra do URP é interno; aqui só se muda o valor em memória, sem salvar o arquivo.</summary>
        private static void SetShadows(UniversalRenderPipelineAsset asset, bool on)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(UniversalRenderPipelineAsset);
            var main = type.GetField("m_MainLightShadowsSupported", flags);
            var any = type.GetField("m_AnyShadowsSupported", flags);
            if (main != null) main.SetValue(asset, on);
            if (any != null) any.SetValue(asset, on);
        }

        private static void Dummy(Vector3 p, Color color)
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Boneco";
            body.transform.position = p + Vector3.up;
            var renderer = body.GetComponent<Renderer>();
            var m = new Material(renderer.sharedMaterial) { color = color };
            renderer.sharedMaterial = m;
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Círculo do time";
            ring.transform.position = p + Vector3.up * 0.03f;
            ring.transform.localScale = new Vector3(1.6f, 0.01f, 1.6f);
            ring.GetComponent<Renderer>().sharedMaterial = m;
        }

        private static void Shot(Camera cam, Vector3 position, Vector3 lookAt, float fov, string path)
        {
            cam.transform.position = position;
            cam.transform.rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
            cam.fieldOfView = fov;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            rt.Create();
            cam.targetTexture = rt;

            // Camera.Render passa pelo laço normal do pipeline, que troca de perfil (Leve/Alto) se ele mudou.
            // Renderiza duas vezes: a primeira só garante que o perfil novo já está ativo.
            cam.Render();
            cam.Render();
            var pipeline = GraphicsSettings.currentRenderPipeline;
            Debug.Log("Captura " + Path.GetFileName(path) + " com " + (pipeline != null ? pipeline.name : "Built-in"));

            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            cam.targetTexture = null;

            File.WriteAllBytes(path, tex.EncodeToJPG(88));
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}
