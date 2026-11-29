using System.Reflection;
using Arena.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Arena.EditorTools
{
    /// <summary>
    /// Cria os perfis de render do URP (Leve e Alto) por código e liga o URP no projeto.
    /// Os arquivos ficam em Resources/Render para o jogo poder trocar de perfil em tempo de execução
    /// (ver <see cref="RenderProfiles"/>). Rodar de novo só ajusta os valores, não duplica nada.
    ///
    /// Leve: sem sombra em tempo real, sem MSAA, sem HDR (padrão; também usado no modo de 120 fps).
    /// Alto: sombra do sol (1 cascata, 1024, até 40 m), MSAA 2x.
    /// </summary>
    [InitializeOnLoad]
    public static class UrpSetup
    {
        private const string Folder = "Assets/Resources/" + RenderProfiles.Folder;

        // ProjectSettings não é versionado: num clone novo o projeto abre no Built-in.
        // Na primeira abertura, liga o URP sozinho (uma vez, depois que a importação terminar).
        static UrpSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (GraphicsSettings.defaultRenderPipeline != null) return;
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                Configure();
            };
        }

        [MenuItem("Arena/Configurar URP (perfis Leve e Alto)")]
        public static void Configure()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", RenderProfiles.Folder);

            var leve = CreateOrUpdate(RenderProfiles.LeveName, false);
            var alto = CreateOrUpdate(RenderProfiles.AltoName, true);

            GraphicsSettings.defaultRenderPipeline = leve;
            // Todos os níveis de qualidade usam o padrão; o jogo troca para o Alto quando o jogador escolhe.
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = null;
            }
            QualitySettings.SetQualityLevel(current, false);

            EditorUtility.SetDirty(leve);
            EditorUtility.SetDirty(alto);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("URP configurado: padrão " + leve.name + ", alternativo " + alto.name + ".");
        }

        private static UniversalRenderPipelineAsset CreateOrUpdate(string name, bool high)
        {
            string assetPath = Folder + "/" + name + ".asset";
            string rendererPath = Folder + "/" + name + "_Renderer.asset";

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.postProcessData = DefaultPostProcessData();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }

            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, assetPath);
            }

            var so = new SerializedObject(asset);
            Set(so, "m_SupportsHDR", false);
            Set(so, "m_MSAA", high ? 2 : 1); // MsaaQuality: 1 = desligado, 2 = 2x
            Set(so, "m_RenderScale", 1f);
            Set(so, "m_RequireDepthTexture", false);
            Set(so, "m_RequireOpaqueTexture", false);
            Set(so, "m_MainLightRenderingMode", 1); // por pixel
            Set(so, "m_MainLightShadowsSupported", high);
            Set(so, "m_MainLightShadowmapResolution", 1024);
            Set(so, "m_AdditionalLightsRenderingMode", 0); // desligado: o brilho vem do shader, não de luzes extras
            Set(so, "m_AdditionalLightShadowsSupported", false);
            Set(so, "m_ShadowDistance", 40f);
            Set(so, "m_ShadowCascadeCount", 1);
            Set(so, "m_SoftShadowsSupported", false);
            Set(so, "m_UseSRPBatcher", true);
            Set(so, "m_SupportsDynamicBatching", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            return asset;
        }

        private static void Set(SerializedObject so, string field, object value)
        {
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning("URP: campo não encontrado " + field);
                return;
            }
            switch (value)
            {
                case bool b: p.boolValue = b; break;
                case float f: p.floatValue = f; break;
                case int i:
                    if (p.propertyType == SerializedPropertyType.Enum) p.enumValueFlag = i;
                    else p.intValue = i;
                    break;
            }
        }

        /// <summary>O URP não expõe o PostProcessData padrão publicamente; sem ele o renderer avisa no console.</summary>
        private static PostProcessData DefaultPostProcessData()
        {
            var method = typeof(PostProcessData).GetMethod("GetDefaultPostProcessData", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            return method != null ? method.Invoke(null, null) as PostProcessData : null;
        }
    }
}
