using System;

namespace Arena.Core
{
    /// <summary>
    /// Grade da névoa de guerra que o jogador vê na tela (Caio, 29/11): o mapa dividido em células de 1 m,
    /// cada uma marcada como vista ou não pelo time do jogador. Usa as mesmas regras de <see cref="VisionRules"/>:
    /// raio de 12 m, paredes e rochas cortam a visão e o alto de um platô só aparece de perto.
    /// Raios partem de cada aliado e param na primeira célula que bloqueia (a parede em si aparece).
    /// Sem alocação depois de criada: os vetores são fixos e reaproveitados a cada atualização.
    /// </summary>
    public sealed class FogOfWarGrid
    {
        /// <summary>Tamanho de cada célula, em metros.</summary>
        public const float DefaultCellSize = 1f;
        /// <summary>Tempo para uma célula clarear ou escurecer por completo (borda suave quando o herói anda).</summary>
        public const float FadeSeconds = 0.35f;
        /// <summary>Valor de célula vista na textura (0 = névoa).</summary>
        public const byte Seen = 255;

        public readonly int Columns;
        public readonly int Rows;
        public readonly float CellSize;
        public readonly float OriginX;
        public readonly float OriginZ;

        private readonly bool[] _blocked;
        private readonly float[] _height;
        private readonly bool[] _visible;

        /// <param name="originX">Canto do mapa com menor x.</param>
        /// <param name="originZ">Canto do mapa com menor z.</param>
        /// <param name="length">Tamanho do mapa em x, em metros.</param>
        /// <param name="width">Tamanho do mapa em z, em metros.</param>
        public FogOfWarGrid(float originX, float originZ, float length, float width, float cellSize = DefaultCellSize)
        {
            CellSize = cellSize > 0f ? cellSize : DefaultCellSize;
            OriginX = originX;
            OriginZ = originZ;
            Columns = Math.Max(1, (int)Math.Ceiling(length / CellSize));
            Rows = Math.Max(1, (int)Math.Ceiling(width / CellSize));
            int count = Columns * Rows;
            _blocked = new bool[count];
            _height = new float[count];
            _visible = new bool[count];
        }

        public int CellCount => Columns * Rows;

        /// <summary>Índice da célula que contém o ponto, ou -1 se ele está fora do mapa.</summary>
        public int IndexAt(float x, float z)
        {
            int c = (int)Math.Floor((x - OriginX) / CellSize);
            int r = (int)Math.Floor((z - OriginZ) / CellSize);
            if (c < 0 || r < 0 || c >= Columns || r >= Rows) return -1;
            return r * Columns + c;
        }

        /// <summary>Centro da célula no plano.</summary>
        public void CellCenter(int index, out float x, out float z)
        {
            x = OriginX + (index % Columns + 0.5f) * CellSize;
            z = OriginZ + (index / Columns + 0.5f) * CellSize;
        }

        public void SetBlocked(int index, bool blocked) => _blocked[index] = blocked;
        public bool IsBlocked(int index) => _blocked[index];
        public void SetHeight(int index, float height) => _height[index] = height;
        public float HeightOf(int index) => _height[index];
        public bool IsVisible(int index) => _visible[index];

        public bool IsVisibleAt(float x, float z)
        {
            int i = IndexAt(x, z);
            return i >= 0 && _visible[i];
        }

        /// <summary>Começa uma atualização: tudo volta a ser névoa.</summary>
        public void Clear() => Array.Clear(_visible, 0, _visible.Length);

        /// <summary>Marca o que um aliado em (x, z), com o pé na altura <paramref name="groundHeight"/>, enxerga.</summary>
        public void Reveal(float x, float z, float groundHeight, float radius = VisionRules.Radius)
        {
            int own = IndexAt(x, z);
            if (own < 0) return;
            _visible[own] = true;

            float step = CellSize * 0.5f;
            // Raios bem próximos: na borda do círculo a distância entre dois raios fica abaixo de meia célula.
            int rays = Math.Max(32, (int)Math.Ceiling(2.0 * Math.PI * radius / step));
            for (int ray = 0; ray < rays; ray++)
            {
                double angle = 2.0 * Math.PI * ray / rays;
                float dx = (float)Math.Cos(angle), dz = (float)Math.Sin(angle);
                int last = own;
                for (float d = step; d <= radius; d += step)
                {
                    int i = IndexAt(x + dx * d, z + dz * d);
                    if (i < 0) break;
                    if (i == last) continue;
                    last = i;
                    var q = new VisionQuery { Distance = d, HeightAboveViewer = _height[i] - groundHeight };
                    if (VisionRules.CanSee(q)) _visible[i] = true;
                    if (_blocked[i]) break;
                }
            }
        }

        /// <summary>
        /// Aproxima cada valor (0 = névoa, 255 = visto) do estado atual, no máximo <paramref name="fraction"/> do caminho
        /// todo por chamada. Devolve verdadeiro se algum valor mudou (só então vale reenviar a textura).
        /// </summary>
        public bool StepFade(byte[] values, float fraction)
        {
            int delta = Math.Max(1, (int)Math.Round(Seen * Math.Min(1f, Math.Max(0f, fraction))));
            bool changed = false;
            int count = Math.Min(values.Length, _visible.Length);
            for (int i = 0; i < count; i++)
            {
                int current = values[i];
                int target = _visible[i] ? Seen : 0;
                if (current == target) continue;
                values[i] = (byte)(current < target ? Math.Min(target, current + delta) : Math.Max(target, current - delta));
                changed = true;
            }
            return changed;
        }
    }
}
