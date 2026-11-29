using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arena.Game
{
    /// <summary>
    /// Monta malhas low poly por código, em coordenadas de mundo, com cor por vértice.
    /// Convenção de cor: rgb = cor da superfície, alfa = brilho (0 = sem brilho, 1 = brilho cheio).
    /// Todas as formas são convexas, então cada triângulo é virado para fora a partir de um ponto interno,
    /// o que evita erros de ordem dos vértices.
    /// </summary>
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>(8192);
        private readonly List<Vector3> _normals = new List<Vector3>(8192);
        private readonly List<Color32> _colors = new List<Color32>(8192);
        private readonly List<int> _triangles = new List<int>(16384);
        private readonly List<Vector2> _uvs = new List<Vector2>(8192);

        public int VertexCount => _vertices.Count;
        public int TriangleCount => _triangles.Count / 3;

        /// <summary>
        /// Dados extras gravados em cada vértice criado a partir de agora (canal uv0 do shader Arena/VertexLit):
        /// x = aceita "topo" automático (neve, musgo) nas faces viradas para cima; y = quanto balança com o vento.
        /// Use <see cref="TopCover"/> e <see cref="Sway"/> e volte para zero depois.
        /// </summary>
        public Vector2 Extra;

        public static readonly Vector2 None = Vector2.zero;
        public static readonly Vector2 TopCover = new Vector2(1f, 0f);
        public static Vector2 Sway(float amount) => new Vector2(0f, amount);

        /// <summary>Triângulo de face plana, virado para longe de <paramref name="inside"/>.</summary>
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color, Vector3 inside)
        {
            Triangle(a, b, c, color, color, color, inside);
        }

        /// <summary>Triângulo com uma cor em cada vértice (céu em gradiente, chão com sombra suave).</summary>
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc, Vector3 inside)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-10f) return;
            Vector3 faceCenter = (a + b + c) / 3f;
            if (Vector3.Dot(normal, faceCenter - inside) < 0f)
            {
                Vector3 t = b;
                b = c;
                c = t;
                Color tc = cb;
                cb = cc;
                cc = tc;
                normal = -normal;
            }
            normal.Normalize();
            int i = _vertices.Count;
            _vertices.Add(a);
            _vertices.Add(b);
            _vertices.Add(c);
            _colors.Add(ca);
            _colors.Add(cb);
            _colors.Add(cc);
            for (int k = 0; k < 3; k++)
            {
                _normals.Add(normal);
                _uvs.Add(Extra);
            }
            _triangles.Add(i);
            _triangles.Add(i + 1);
            _triangles.Add(i + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, Vector3 inside)
        {
            Triangle(a, b, c, color, inside);
            Triangle(a, c, d, color, inside);
        }

        /// <summary>
        /// Cúpula de céu centrada em <paramref name="center"/>, com gradiente do horizonte ao topo.
        /// As faces ficam viradas para fora; o shader Arena/Sky desenha o lado de dentro.
        /// </summary>
        public void SkyDome(Vector3 center, float radius, Color top, Color horizon, Color bottom, int segments = 24)
        {
            // Anéis de latitude: de -30° (abaixo do horizonte, some na névoa do abismo) até o topo.
            float[] lat = { -30f, -5f, 8f, 25f, 50f, 90f };
            Color[] col = { bottom, horizon, horizon, Color.Lerp(horizon, top, 0.45f), Color.Lerp(horizon, top, 0.85f), top };
            for (int r = 0; r + 1 < lat.Length; r++)
            {
                float a0 = lat[r] * Mathf.Deg2Rad, a1 = lat[r + 1] * Mathf.Deg2Rad;
                for (int s = 0; s < segments; s++)
                {
                    float b0 = s * Mathf.PI * 2f / segments, b1 = (s + 1) * Mathf.PI * 2f / segments;
                    Vector3 p00 = center + radius * new Vector3(Mathf.Cos(a0) * Mathf.Cos(b0), Mathf.Sin(a0), Mathf.Cos(a0) * Mathf.Sin(b0));
                    Vector3 p01 = center + radius * new Vector3(Mathf.Cos(a0) * Mathf.Cos(b1), Mathf.Sin(a0), Mathf.Cos(a0) * Mathf.Sin(b1));
                    Vector3 p10 = center + radius * new Vector3(Mathf.Cos(a1) * Mathf.Cos(b0), Mathf.Sin(a1), Mathf.Cos(a1) * Mathf.Sin(b0));
                    Vector3 p11 = center + radius * new Vector3(Mathf.Cos(a1) * Mathf.Cos(b1), Mathf.Sin(a1), Mathf.Cos(a1) * Mathf.Sin(b1));
                    Triangle(p00, p01, p11, col[r], col[r], col[r + 1], center);
                    if (r + 2 < lat.Length) Triangle(p00, p11, p10, col[r], col[r + 1], col[r + 1], center);
                }
            }
        }

        /// <summary>Quadrilátero qualquer com uma cor por canto, virado para longe de <paramref name="inside"/>.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ca, Color cb, Color cc, Color cd, Vector3 inside)
        {
            Triangle(a, b, c, ca, cb, cc, inside);
            Triangle(a, c, d, ca, cc, cd, inside);
        }

        /// <summary>Quadrado horizontal virado para cima, com uma cor em cada canto (chão suave).</summary>
        public void GroundQuad(float x0, float z0, float x1, float z1, float y, Color c00, Color c01, Color c11, Color c10)
        {
            int i = _vertices.Count;
            _vertices.Add(new Vector3(x0, y, z0));
            _vertices.Add(new Vector3(x0, y, z1));
            _vertices.Add(new Vector3(x1, y, z1));
            _vertices.Add(new Vector3(x1, y, z0));
            _colors.Add(c00);
            _colors.Add(c01);
            _colors.Add(c11);
            _colors.Add(c10);
            for (int k = 0; k < 4; k++)
            {
                _normals.Add(Vector3.up);
                _uvs.Add(Extra);
            }
            // Sentido horário visto de cima = face para cima na Unity.
            _triangles.Add(i);
            _triangles.Add(i + 1);
            _triangles.Add(i + 2);
            _triangles.Add(i);
            _triangles.Add(i + 2);
            _triangles.Add(i + 3);
        }

        /// <summary>Caixa sem a face de baixo (que nunca aparece).</summary>
        public void Box(Vector3 center, Vector3 size, Quaternion rotation, Color side, Color top)
        {
            Vector3 h = size * 0.5f;
            var p = new Vector3[8];
            p[0] = center + rotation * new Vector3(-h.x, -h.y, -h.z);
            p[1] = center + rotation * new Vector3(h.x, -h.y, -h.z);
            p[2] = center + rotation * new Vector3(h.x, -h.y, h.z);
            p[3] = center + rotation * new Vector3(-h.x, -h.y, h.z);
            p[4] = center + rotation * new Vector3(-h.x, h.y, -h.z);
            p[5] = center + rotation * new Vector3(h.x, h.y, -h.z);
            p[6] = center + rotation * new Vector3(h.x, h.y, h.z);
            p[7] = center + rotation * new Vector3(-h.x, h.y, h.z);
            Quad(p[4], p[5], p[6], p[7], top, center);
            Quad(p[0], p[1], p[5], p[4], side, center);
            Quad(p[3], p[2], p[6], p[7], side, center);
            Quad(p[0], p[3], p[7], p[4], Shade(side, 0.9f), center);
            Quad(p[1], p[2], p[6], p[5], Shade(side, 0.9f), center);
        }

        /// <summary>Escurece ou clareia mantendo o brilho (alfa).</summary>
        public static Color Shade(Color c, float factor)
        {
            return new Color(c.r * factor, c.g * factor, c.b * factor, c.a);
        }

        public void Box(Vector3 center, Vector3 size, Quaternion rotation, Color color)
        {
            Box(center, size, rotation, color, color);
        }

        /// <summary>
        /// Prisma/tronco de cone ao longo do eixo Y local, a partir do centro da base.
        /// Com raio de cima zero vira cone. Serve para colunas, troncos, braseiros, tufos de capim.
        /// </summary>
        public void Prism(Vector3 baseCenter, float radiusBottom, float radiusTop, float height, int sides,
            Quaternion rotation, Color side, Color top, bool cap = true)
        {
            sides = Mathf.Max(3, sides);
            Vector3 inside = baseCenter + rotation * new Vector3(0f, height * 0.5f, 0f);
            Vector3 topCenter = baseCenter + rotation * new Vector3(0f, height, 0f);
            var bottom = new Vector3[sides];
            var upper = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                bottom[i] = baseCenter + rotation * new Vector3(cx * radiusBottom, 0f, cz * radiusBottom);
                upper[i] = baseCenter + rotation * new Vector3(cx * radiusTop, height, cz * radiusTop);
            }
            bool pointy = radiusTop < 0.001f;
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                if (pointy) Triangle(bottom[i], bottom[j], topCenter, side, inside);
                else Quad(bottom[i], bottom[j], upper[j], upper[i], side, inside);
            }
            if (cap && !pointy)
                for (int i = 0; i < sides; i++)
                    Triangle(upper[i], upper[(i + 1) % sides], topCenter, top, inside);
        }

        /// <summary>
        /// Rampa em cunha: começa no chão em <paramref name="lowEdgeCenter"/> e sobe <paramref name="height"/>
        /// ao longo de <paramref name="uphill"/> por <paramref name="length"/> metros (a face de trás encosta no platô e é omitida).
        /// </summary>
        public void Wedge(Vector3 lowEdgeCenter, Vector3 uphill, float width, float length, float height, Color slope, Color side)
        {
            uphill.y = 0f;
            uphill.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, uphill) * (width * 0.5f);
            Vector3 lowL = lowEdgeCenter - right, lowR = lowEdgeCenter + right;
            Vector3 backL = lowL + uphill * length, backR = lowR + uphill * length;
            Vector3 topL = backL + Vector3.up * height, topR = backR + Vector3.up * height;
            Vector3 inside = lowEdgeCenter + uphill * (length * 0.66f) + Vector3.up * (height * 0.33f);
            Quad(lowL, lowR, topR, topL, slope, inside);
            Triangle(lowL, backL, topL, side, inside);
            Triangle(lowR, backR, topR, side, inside);
        }

        /// <summary>Disco plano horizontal (base de loja, altar, poça de brilho).</summary>
        public void Disc(Vector3 center, float radius, int sides, Color color)
        {
            Vector3 below = center + Vector3.down;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Triangle(center, center + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius,
                    center + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius, color, below);
            }
        }

        /// <summary>Anel plano horizontal (runas no chão, contorno de praça).</summary>
        public void Ring(Vector3 center, float innerRadius, float outerRadius, int sides, Color color)
        {
            Vector3 below = center + Vector3.down;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Quad(center + d0 * innerRadius, center + d0 * outerRadius, center + d1 * outerRadius, center + d1 * innerRadius,
                    color, below);
            }
        }

        /// <summary>Faixa fina sobre o chão seguindo uma linha (rachaduras de brasa, frisos dourados).</summary>
        public void Strip(IList<Vector3> points, float width, Color color)
        {
            for (int i = 0; i + 1 < points.Count; i++)
            {
                Vector3 a = points[i], b = points[i + 1];
                Vector3 dir = b - a;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-6f) continue;
                Vector3 side = new Vector3(-dir.z, 0f, dir.x).normalized * (width * 0.5f);
                Vector3 below = (a + b) * 0.5f + Vector3.down;
                // Prolonga um pouco cada pedaço para fechar as emendas.
                Vector3 ext = dir.normalized * (width * 0.3f);
                Quad(a - side - ext, a + side - ext, b + side + ext, b - side + ext, color, below);
            }
        }

        /// <summary>
        /// Rocha low poly: octaedro subdividido com deformação por ruído, base achatada.
        /// <paramref name="baseCenter"/> é o centro da base; <paramref name="size"/> é largura, altura e profundidade.
        /// </summary>
        public void Rock(Vector3 baseCenter, Vector3 size, Quaternion rotation, Color color, int seed, int detail = 1,
            float roughness = 0.3f)
        {
            var tris = new List<Vector3>(8 * 3 * 16);
            Vector3 px = Vector3.right, nx = Vector3.left, py = Vector3.up, ny = Vector3.down, pz = Vector3.forward, nz = Vector3.back;
            AddOcta(tris, py, px, pz);
            AddOcta(tris, py, pz, nx);
            AddOcta(tris, py, nx, nz);
            AddOcta(tris, py, nz, px);
            AddOcta(tris, ny, pz, px);
            AddOcta(tris, ny, nx, pz);
            AddOcta(tris, ny, nz, nx);
            AddOcta(tris, ny, px, nz);
            for (int d = 0; d < detail; d++) tris = Subdivide(tris);

            const float floor = -0.35f;
            Vector3 inside = baseCenter + rotation * new Vector3(0f, size.y * 0.4f, 0f);
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = Shape(tris[i], size, seed, roughness, floor);
                Vector3 b = Shape(tris[i + 1], size, seed, roughness, floor);
                Vector3 c = Shape(tris[i + 2], size, seed, roughness, floor);
                float shade = 0.88f + 0.22f * Hash01((tris[i] + tris[i + 1] + tris[i + 2]) * 0.333f, seed + 7);
                Color faceColor = new Color(color.r * shade, color.g * shade, color.b * shade, color.a);
                Triangle(baseCenter + rotation * a, baseCenter + rotation * b, baseCenter + rotation * c, faceColor, inside);
            }
        }

        private static void AddOcta(List<Vector3> list, Vector3 a, Vector3 b, Vector3 c)
        {
            list.Add(a);
            list.Add(b);
            list.Add(c);
        }

        private static List<Vector3> Subdivide(List<Vector3> tris)
        {
            var result = new List<Vector3>(tris.Count * 4);
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = tris[i], b = tris[i + 1], c = tris[i + 2];
                Vector3 ab = ((a + b) * 0.5f).normalized, bc = ((b + c) * 0.5f).normalized, ca = ((c + a) * 0.5f).normalized;
                AddOcta(result, a, ab, ca);
                AddOcta(result, ab, b, bc);
                AddOcta(result, ca, bc, c);
                AddOcta(result, ab, bc, ca);
            }
            return result;
        }

        private static Vector3 Shape(Vector3 unit, Vector3 size, int seed, float roughness, float floor)
        {
            Vector3 p = unit * (1f + (Hash01(unit, seed) - 0.5f) * 2f * roughness);
            float y = Mathf.Max(p.y, floor);
            // Leva y de [floor, ~1.3] para [0, altura].
            float yn = (y - floor) / (1f + roughness - floor);
            return new Vector3(p.x * size.x * 0.5f, yn * size.y, p.z * size.z * 0.5f);
        }

        /// <summary>Número entre 0 e 1 estável para a mesma posição (mesma rocha em todos os aparelhos).</summary>
        public static float Hash01(Vector3 p, int seed)
        {
            unchecked
            {
                int h = seed * 374761393;
                h = h * 31 + Mathf.RoundToInt(p.x * 1000f);
                h = h * 31 + Mathf.RoundToInt(p.y * 1000f);
                h = h * 31 + Mathf.RoundToInt(p.z * 1000f);
                h ^= h >> 13;
                h *= 1274126177;
                h ^= h >> 16;
                return (h & 0x7fffffff) / (float)int.MaxValue;
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (_vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
