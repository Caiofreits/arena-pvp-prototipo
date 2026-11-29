using System.Collections.Generic;
using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Retrato do rosto de cada campeão para o placar: o modelo 3D por peças é montado longe do mapa, uma câmera filma
    /// a cabeça para uma textura pequena por um quadro e depois tudo é desmontado. A textura fica guardada por campeão.
    /// Quando chegar a arte de verdade, um retrato desenhado entra aqui no lugar.
    /// </summary>
    public static class ChampionPortraits
    {
        private const int Size = 96;
        private static readonly Vector3 Origin = new Vector3(-3000f, 0f, -3000f);

        private sealed class Pending
        {
            public GameObject Stage;
            public Camera Camera;
            public int Frames;
        }

        private static readonly Dictionary<string, RenderTexture> Textures = new Dictionary<string, RenderTexture>();
        private static readonly List<Pending> Shooting = new List<Pending>();

        /// <summary>Retrato do campeão. No primeiro pedido a textura ainda está sendo filmada (fica pronta no quadro seguinte).</summary>
        public static Texture Get(ChampionData data)
        {
            if (data == null) return null;
            if (Textures.TryGetValue(data.id, out var rt) && rt != null) return rt;

            rt = new RenderTexture(Size, Size, 16) { name = "Retrato " + data.id };
            Textures[data.id] = rt;

            var stage = new GameObject("Retrato " + data.id);
            stage.transform.position = Origin + new Vector3(Textures.Count * 20f, 0f, 0f);
            var rig = ChampionModel.Build(data, stage.transform);
            float h = rig.Height;
            Vector3 face = stage.transform.position + Vector3.up * (h * 0.86f);

            var cam = new GameObject("Câmera do retrato").AddComponent<Camera>();
            cam.transform.SetParent(stage.transform, false);
            // O modelo olha para +Z (como na vitrine da loja): a câmera fica de frente, um pouco acima.
            cam.transform.position = face + new Vector3(0.25f * h, 0.05f * h, 0.62f * h);
            cam.transform.LookAt(face);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.11f, 0.16f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 6f;
            cam.targetTexture = rt;
            Shooting.Add(new Pending { Stage = stage, Camera = cam });
            return rt;
        }

        /// <summary>Chame uma vez por quadro (Update do HUD): desmonta o que já foi filmado.</summary>
        public static void Tick()
        {
            for (int i = Shooting.Count - 1; i >= 0; i--)
            {
                var p = Shooting[i];
                // Dois quadros garantem que a câmera renderizou pelo menos uma vez.
                if (++p.Frames < 2) continue;
                if (p.Camera != null) p.Camera.targetTexture = null;
                if (p.Stage != null) Object.Destroy(p.Stage);
                Shooting.RemoveAt(i);
            }
        }
    }
}
