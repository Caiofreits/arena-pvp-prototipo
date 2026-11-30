using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Névoa de guerra na tela (Caio, 29/11): o que o time do jogador local não enxerga fica escuro e sem cor.
    /// A grade (<see cref="FogOfWarGrid"/>, regras no Core) é recalculada 10 vezes por segundo a partir dos aliados vivos;
    /// cada célula de 1 m vira um pixel de uma textura pequena (120 x 60 ou 160 x 80) que o shader do cenário
    /// (Arena/VertexLit) lê para escurecer chão, cenário e mobs. A borda clareia e escurece aos poucos.
    /// Custo: alguns milhares de passos de raio por aliado a cada 0,1 s e uma textura de até 12,8 KB reenviada
    /// só quando algo muda. Sem alocação por quadro.
    /// Heróis inimigos continuam escondidos pelo <see cref="VisionSystem"/>; aqui é só o visual do terreno.
    /// </summary>
    public sealed class FogOfWar : MonoBehaviour
    {
        public static FogOfWar Instance { get; private set; }

        private static readonly int FogTexId = Shader.PropertyToID("_ArenaFogTex");
        private static readonly int FogRectId = Shader.PropertyToID("_ArenaFogRect");
        private static readonly int FogOnId = Shader.PropertyToID("_ArenaFogOn");
        private static readonly int FogTintId = Shader.PropertyToID("_ArenaFogTint");

        /// <summary>Altura em que a grade procura rochas e muros (a dos olhos, como no <see cref="VisionSystem"/>).</summary>
        private const float ProbeHeight = 1.2f;

        /// <summary>Time cuja visão aparece na tela (o do jogador local).</summary>
        public int Team;

        private FogOfWarGrid _grid;
        private byte[] _values;
        private Texture2D _texture;
        private float _timer;
        private readonly Collider[] _probe = new Collider[8];

        public FogOfWarGrid Grid => _grid;
        /// <summary>Quanto cada célula está clara agora (0 = névoa, 255 = vista), já com a transição. O minimapa lê daqui.</summary>
        public byte[] Values => _values;

        /// <summary>Liga a névoa para o time do jogador local, com a grade do mapa atual.</summary>
        public static FogOfWar Create(Transform parent, int team)
        {
            var go = new GameObject("Névoa de guerra");
            go.transform.SetParent(parent, false);
            var fog = go.AddComponent<FogOfWar>();
            fog.Team = team;
            Instance = fog; // Awake não roda no editor (capturas), então marca aqui também.
            fog.Build();
            return fog;
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Shader.SetGlobalFloat(FogOnId, 0f);
            if (_texture == null) return;
            if (Application.isPlaying) Destroy(_texture);
            else DestroyImmediate(_texture);
        }

        /// <summary>Monta a grade: onde há rocha ou muro e a altura do chão em cada célula (uma vez, ao criar).</summary>
        public void Build()
        {
            float length = ArenaLayout.Length, width = ArenaLayout.Width;
            _grid = new FogOfWarGrid(-length * 0.5f, -width * 0.5f, length, width);
            Physics.SyncTransforms();
            Vector3 half = new Vector3(_grid.CellSize * 0.45f, 0.6f, _grid.CellSize * 0.45f);
            for (int i = 0; i < _grid.CellCount; i++)
            {
                _grid.CellCenter(i, out float x, out float z);
                var center = new Vector3(x, 0f, z);
                float ground = ArenaGround.HeightAt(center);
                _grid.SetHeight(i, ground);
                center.y = ground + ProbeHeight;
                int hits = Physics.OverlapBoxNonAlloc(center, half, _probe, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int h = 0; h < hits && !blocked; h++)
                    blocked = _probe[h].GetComponent<VisionBlocker>() != null;
                _grid.SetBlocked(i, blocked);
            }

            _values = new byte[_grid.CellCount];
            _texture = new Texture2D(_grid.Columns, _grid.Rows, TextureFormat.R8, false, true)
            {
                name = "Névoa de guerra",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            Upload();
            Shader.SetGlobalTexture(FogTexId, _texture);
            Shader.SetGlobalVector(FogRectId, new Vector4(_grid.OriginX, _grid.OriginZ, 1f / length, 1f / width));
            Shader.SetGlobalColor(FogTintId, new Color(0.12f, 0.16f, 0.3f));
            Shader.SetGlobalFloat(FogOnId, 1f);
        }

        /// <summary>Desliga a névoa no shader (o OnDestroy não roda no editor, nas capturas).</summary>
        public static void TurnOff() => Shader.SetGlobalFloat(FogOnId, 0f);

        /// <summary>Liga a névoa de novo (vídeo de espectador: a visão de cima tira, a visão de um campeão põe).</summary>
        public static void TurnOn()
        {
            if (Instance != null && Instance._texture != null) Shader.SetGlobalFloat(FogOnId, 1f);
        }

        private void Update()
        {
            if (_grid == null) return;
            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                _timer = 1f / VisionRules.UpdatesPerSecond;
                Recompute();
            }
            if (_grid.StepFade(_values, Time.deltaTime / FogOfWarGrid.FadeSeconds)) Upload();
        }

        private void Recompute()
        {
            var match = MatchManager.Instance;
            if (match == null) return;
            _grid.Clear();
            var champions = match.Champions;
            for (int i = 0; i < champions.Count; i++)
            {
                var c = champions[i];
                if (c == null || c.IsDead || c.Team != Team) continue;
                Vector3 p = c.transform.position;
                _grid.Reveal(p.x, p.z, p.y);
            }
        }

        /// <summary>Para capturas: revela a partir destes pontos e já mostra o resultado final, sem a transição.</summary>
        public void RevealNow(Vector3[] viewers)
        {
            _grid.Clear();
            for (int i = 0; i < viewers.Length; i++) _grid.Reveal(viewers[i].x, viewers[i].z, ArenaGround.HeightAt(viewers[i]));
            _grid.StepFade(_values, 1f);
            Upload();
        }

        private void Upload()
        {
            _texture.SetPixelData(_values, 0);
            _texture.Apply(false);
        }
    }
}
