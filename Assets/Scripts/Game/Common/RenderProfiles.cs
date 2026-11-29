using UnityEngine;
using UnityEngine.Rendering;

namespace Arena.Game
{
    /// <summary>
    /// Perfis de gráficos do URP: Leve (padrão, também no modo de 120 fps) e Alto (sombra do sol e MSAA 2x).
    /// Os arquivos são criados pelo menu Arena > Configurar URP e ficam em Resources/Render.
    /// A escolha fica salva no aparelho. Sem os arquivos (projeto antigo), não faz nada.
    /// </summary>
    public static class RenderProfiles
    {
        public const string Folder = "Render";
        public const string LeveName = "URP-Leve";
        public const string AltoName = "URP-Alto";
        private const string PrefKey = "arena.graficos.alto";

        public static bool High { get; private set; }

        /// <summary>Aplica o perfil salvo. Chamar uma vez ao iniciar.</summary>
        public static void ApplySaved()
        {
            Apply(PlayerPrefs.GetInt(PrefKey, 0) == 1);
        }

        public static void Toggle()
        {
            Apply(!High);
            PlayerPrefs.SetInt(PrefKey, High ? 1 : 0);
            PlayerPrefs.Save();
        }

        private static void Apply(bool high)
        {
            var asset = Resources.Load<RenderPipelineAsset>(Folder + "/" + (high ? AltoName : LeveName));
            if (asset == null) return;
            High = high;
            QualitySettings.renderPipeline = asset;
        }
    }
}
