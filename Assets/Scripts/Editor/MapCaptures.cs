using System.IO;
using System.Reflection;
using Arena.Core;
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
    /// Monta o mapa numa cena vazia temporária, igual ao jogo (mesmo ArenaMapBuilder), com bonecos para escala.
    /// Cada mapa sai nos dois tamanhos: arena pequena (120 x 60, 1x1 e 2x2) com geral, jogo, jogo-leve, centro e planta;
    /// arena grande (160 x 80, 3x3 a 5x5) com geral-grande, jogo-grande, centro-grande e planta-grande.
    /// A "planta" é a vista de cima com marcas: lojas comuns (branco), míticas (dourado), acampamentos pequenos (verde),
    /// médios (laranja), grandes (vermelho), grupos soltos (ciano) e renascimentos (azul e vermelho).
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
                    foreach (var size in new[] { ArenaSize.Pequena, ArenaSize.Grande })
                    {
                        ArenaLayout.Configure(size);
                        string suffix = size == ArenaSize.Grande ? "-grande" : "";
                        string folder = MapFolder(root, theme.Id);

                        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                        var cam = camGo.AddComponent<Camera>();
                        cam.fieldOfView = 60f;
                        cam.nearClipPlane = 0.3f;
                        var sun = new GameObject("Sol").AddComponent<Light>();
                        sun.type = LightType.Directional;
                        RenderSettings.sun = sun;

                        var world = new GameObject("Mundo").transform;
                        ArenaMapBuilder.Build(theme, world);
                        cam.farClipPlane = Mathf.Max(cam.farClipPlane, 700f);
                        sun.shadows = LightShadows.Hard; // só aparece no perfil Alto (o Leve não tem sombra)

                        // Cena de jogo perto do primeiro acampamento pequeno do lado azul.
                        Vector3 focus = FirstBlueSmallCamp() + new Vector3(2f, 0f, -4f);
                        Dummy(focus + new Vector3(-1f, 0f, -1.5f), new Color(0.25f, 0.45f, 1f));
                        Dummy(focus + new Vector3(1.5f, 0f, 0f), new Color(1f, 0.3f, 0.25f));
                        Vector3 mythic = ArenaLayout.MythicShops[0];
                        Dummy(mythic + new Vector3(2.5f, 0f, -3f), new Color(0.25f, 0.45f, 1f));

                        // Vista geral: o mesmo ângulo de antes, afastado na proporção do mapa; a névoa vai junto.
                        float k = ArenaLayout.Length / ArenaLayout.ReferenceLength;
                        float fogStart = RenderSettings.fogStartDistance, fogEnd = RenderSettings.fogEndDistance;
                        RenderSettings.fogStartDistance = fogStart * k;
                        RenderSettings.fogEndDistance = fogEnd * k;
                        SetHigh(active, true);
                        Shot(cam, new Vector3(0f, 44f, -36f) * k, new Vector3(0f, 0f, -2f * k), 50f, Path.Combine(folder, "geral" + suffix + ".jpg"));
                        var markers = Markers();
                        ShotTop(cam, Path.Combine(folder, "planta" + suffix + ".jpg"));
                        Object.DestroyImmediate(markers);
                        RenderSettings.fogStartDistance = fogStart;
                        RenderSettings.fogEndDistance = fogEnd;

                        // Mesma câmera do jogo (isométrica: lente de 34° a 38 m, 55° de inclinação).
                        Vector3 game = FollowCamera.DefaultOffset;
                        float gameFov = FollowCamera.FieldOfView;
                        Shot(cam, focus + game, focus, gameFov, Path.Combine(folder, "jogo" + suffix + ".jpg"));
                        Vector3 plaza = mythic + new Vector3(0f, 0f, 1f);
                        Shot(cam, plaza + game, plaza, gameFov, Path.Combine(folder, "centro" + suffix + ".jpg"));
                        if (size == ArenaSize.Pequena)
                        {
                            // Névoa de guerra: o boneco azul enxerga 12 m; o resto fica escuro.
                            var fog = FogOfWar.Create(world, 0);
                            fog.RevealNow(new[] { focus + new Vector3(-1f, 0f, -1.5f) });
                            Shot(cam, focus + game, focus, gameFov, Path.Combine(folder, "jogo-nevoa.jpg"));
                            Object.DestroyImmediate(fog.gameObject);
                            FogOfWar.TurnOff();

                            SetHigh(active, false);
                            Shot(cam, focus + game, focus, gameFov, Path.Combine(folder, "jogo-leve.jpg"));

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
                        }
                        SetHigh(active, false);
                        Debug.Log("Capturas do mapa " + theme.Name + " (" + ArenaLayout.Length + " x " + ArenaLayout.Width + ") salvas em " + folder);
                    }
                }
                ArenaLayout.Configure(ArenaSize.Pequena);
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

        private static Vector3 FirstBlueSmallCamp()
        {
            foreach (var c in ArenaLayout.Camps)
                if (c.Kind == MobKind.Pequeno && c.Center.x < 0f) return c.Center;
            return ArenaLayout.SpawnBlue * 0.5f;
        }

        /// <summary>Discos coloridos sobre cada lugar de jogo (só para a planta).</summary>
        private static GameObject Markers()
        {
            var root = new GameObject("Marcas da planta");
            foreach (var p in ArenaLayout.CommonShops) Marker(root, p, 3f, new Color(1f, 1f, 1f));
            foreach (var p in ArenaLayout.MythicShops) Marker(root, p, 4.5f, new Color(1f, 0.8f, 0.15f));
            foreach (var c in ArenaLayout.Camps)
            {
                Color color = c.Kind == MobKind.Pequeno ? new Color(0.3f, 0.9f, 0.3f)
                    : c.Kind == MobKind.Medio ? new Color(1f, 0.55f, 0.1f) : new Color(0.9f, 0.15f, 0.15f);
                Marker(root, c.Center, c.Kind == MobKind.Grande ? 4f : 3f, color);
            }
            foreach (var p in ArenaLayout.RoamingGroups) Marker(root, p, 2.2f, new Color(0.2f, 0.9f, 1f));
            Marker(root, ArenaLayout.SpawnBlue, 5f, new Color(0.2f, 0.4f, 1f));
            Marker(root, ArenaLayout.SpawnRed, 5f, new Color(1f, 0.25f, 0.25f));
            return root;
        }

        private static void Marker(GameObject root, Vector3 p, float diameter, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.transform.SetParent(root.transform, false);
            go.transform.position = p + Vector3.up * 3.5f;
            go.transform.localScale = new Vector3(diameter, 0.05f, diameter);
            var renderer = go.GetComponent<Renderer>();
            var m = new Material(renderer.sharedMaterial) { color = color };
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * 0.8f);
            renderer.sharedMaterial = m;
        }

        /// <summary>Vista de cima, ortográfica, do mapa inteiro com uma margem.</summary>
        private static void ShotTop(Camera cam, string path)
        {
            bool ortho = cam.orthographic;
            float size = cam.orthographicSize;
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(ArenaLayout.Width * 0.5f + 4f, (ArenaLayout.Length * 0.5f + 4f) * Height / Width);
            Shot(cam, new Vector3(0f, 150f, 0f), new Vector3(0f, 0f, 0.001f), 60f, path);
            cam.orthographic = ortho;
            cam.orthographicSize = size;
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
