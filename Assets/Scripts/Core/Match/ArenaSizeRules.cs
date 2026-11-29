using System;
using System.Collections.Generic;

namespace Arena.Core
{
    /// <summary>Tamanho da arena, escolhido pelo modo (jogadores por time).</summary>
    public enum ArenaSize
    {
        /// <summary>1x1 e 2x2.</summary>
        Pequena,
        /// <summary>3x3, 4x4 e 5x5.</summary>
        Grande,
    }

    public enum CampKind
    {
        /// <summary>2 combatentes + 1 conjurador.</summary>
        Pequeno,
        /// <summary>Elite.</summary>
        Medio,
        /// <summary>Elite reforçado (os do eixo central recebem o chefe).</summary>
        Grande,
    }

    /// <summary>Ponto no plano do mapa (x = comprimento, de azul a vermelho; z = largura, sul a norte).</summary>
    public struct ArenaPoint
    {
        public float X;
        public float Z;

        public ArenaPoint(float x, float z)
        {
            X = x;
            Z = z;
        }

        /// <summary>O mesmo ponto girado 180° em volta do centro (lado vermelho).</summary>
        public ArenaPoint Mirrored => new ArenaPoint(-X, -Z);

        public bool IsCenter => X == 0f && Z == 0f;

        public static float Distance(ArenaPoint a, ArenaPoint b)
        {
            float dx = a.X - b.X, dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public override string ToString() => "(" + X + "; " + Z + ")";
    }

    public struct CampSpot
    {
        public ArenaPoint Position;
        public CampKind Kind;
        /// <summary>Acampamento grande no eixo central (norte ou sul): é onde o chefe nasce.</summary>
        public bool BossCamp;

        public CampSpot(ArenaPoint position, CampKind kind)
        {
            Position = position;
            Kind = kind;
            BossCamp = kind == CampKind.Grande && position.X == 0f;
        }
    }

    /// <summary>Onde fica cada coisa numa arena de um tamanho (montado por <see cref="ArenaSizeRules.Build"/>).</summary>
    public sealed class ArenaLayoutData
    {
        public ArenaSize Size;
        public float Length;
        public float Width;
        public ArenaPoint SpawnBlue;
        public ArenaPoint SpawnRed;
        public ArenaPoint[] MythicShops;
        public ArenaPoint[] CommonShops;
        public CampSpot[] Camps;
        /// <summary>Grupos soltos de 2 mobs pequenos (combatente + conjurador) pelos caminhos.</summary>
        public ArenaPoint[] RoamingGroups;

        public int CampCount(CampKind kind)
        {
            int n = 0;
            foreach (var c in Camps) if (c.Kind == kind) n++;
            return n;
        }
    }

    /// <summary>Gold por segundo que um acampamento de cada tipo rende se for limpo assim que renasce.</summary>
    public struct CampGoldRates
    {
        public float SmallCamp;
        public float MediumCamp;
        public float LargeCamp;
        public float RoamingGroup;

        /// <summary>
        /// Monta a partir dos números de mobs.json: o pequeno tem 2 combatentes + 1 conjurador e o grupo solto
        /// 1 combatente + 1 conjurador (mesmo renascimento do pequeno).
        /// </summary>
        public static CampGoldRates From(float fighterGold, float casterGold, float smallRespawn, float eliteGold, float eliteRespawn,
            float reinforcedGold, float reinforcedRespawn)
        {
            return new CampGoldRates
            {
                SmallCamp = Rate(2f * fighterGold + casterGold, smallRespawn),
                MediumCamp = Rate(eliteGold, eliteRespawn),
                LargeCamp = Rate(reinforcedGold, reinforcedRespawn),
                RoamingGroup = Rate(fighterGold + casterGold, smallRespawn),
            };
        }

        private static float Rate(float gold, float respawn) => respawn > 0f ? gold / respawn : 0f;
    }

    /// <summary>
    /// Tamanho da arena por modo (decisão do Caio em 29/11): 120 x 60 m para 1x1 e 2x2, 160 x 80 m para 3x3 a 5x5.
    /// Quantidades de lojas, acampamentos e grupos soltos por tamanho, e as posições de cada um (só a metade azul;
    /// o lado vermelho é o azul girado 180°). As posições estão em metros do tamanho de projeto e são escaladas se o
    /// tamanho mudar, então trocar só os números de comprimento e largura já funciona.
    /// </summary>
    public static class ArenaSizeRules
    {
        public const float SmallLength = 120f;
        public const float SmallWidth = 60f;
        public const float LargeLength = 160f;
        public const float LargeWidth = 80f;

        /// <summary>Até 2 jogadores por time usa a arena pequena; de 3 a 5, a grande.</summary>
        public const int MaxPlayersPerTeamSmall = 2;
        public const int MaxPlayersPerTeam = 5;

        public const int SmallCommonShops = 8;
        public const int SmallMythicShops = 1;
        public const int SmallSmallCamps = 6;
        public const int SmallMediumCamps = 4;
        public const int SmallLargeCamps = 2;
        public const int SmallRoamingGroups = 10;

        public const int LargeCommonShops = 12;
        public const int LargeMythicShops = 2;
        public const int LargeSmallCamps = 8;
        public const int LargeMediumCamps = 8;
        public const int LargeLargeCamps = 4;
        public const int LargeRoamingGroups = 16;

        /// <summary>Mobs por grupo solto: 1 combatente + 1 conjurador.</summary>
        public const int RoamingGroupSize = 2;

        // Referência para o gold: o mapa antigo de 60 x 30 m no 1x1 (2 pequenos, 2 médios, 2 grandes), cuja curva
        // dava perto dos ~8.300 de gold por jogador em 12 min do GDD.
        public const int ReferenceSmallCamps = 2;
        public const int ReferenceMediumCamps = 2;
        public const int ReferenceLargeCamps = 2;
        public const int ReferencePlayersPerTeam = 1;

        /// <summary>
        /// Até este modo (1x1) cada mob dá o gold cheio, sem reduzir pela quantidade de mobs: o 1x1 é para comprar
        /// rápido e ir para as lutas (decisão do Caio, 29/11). Com 61 mobs, quem farma tudo passa dos ~8.300 em 12 min.
        /// </summary>
        public const int FullMobGoldMaxPlayersPerTeam = 1;

        /// <summary>Distâncias mínimas que o layout respeita (conferidas nos testes).</summary>
        public const float MinRoamingToSpawn = 12f;
        public const float MinRoamingToShop = 9f;

        public static ArenaSize ForPlayersPerTeam(int playersPerTeam)
        {
            if (playersPerTeam < 1 || playersPerTeam > MaxPlayersPerTeam)
                throw new ArgumentOutOfRangeException(nameof(playersPerTeam), "De 1 a " + MaxPlayersPerTeam + " jogadores por time.");
            return playersPerTeam <= MaxPlayersPerTeamSmall ? ArenaSize.Pequena : ArenaSize.Grande;
        }

        public static float Length(ArenaSize size) => size == ArenaSize.Grande ? LargeLength : SmallLength;
        public static float Width(ArenaSize size) => size == ArenaSize.Grande ? LargeWidth : SmallWidth;

        public static int CommonShops(ArenaSize size) => size == ArenaSize.Grande ? LargeCommonShops : SmallCommonShops;
        public static int MythicShops(ArenaSize size) => size == ArenaSize.Grande ? LargeMythicShops : SmallMythicShops;
        public static int RoamingGroups(ArenaSize size) => size == ArenaSize.Grande ? LargeRoamingGroups : SmallRoamingGroups;

        public static int Camps(ArenaSize size, CampKind kind)
        {
            bool large = size == ArenaSize.Grande;
            switch (kind)
            {
                case CampKind.Pequeno: return large ? LargeSmallCamps : SmallSmallCamps;
                case CampKind.Medio: return large ? LargeMediumCamps : SmallMediumCamps;
                default: return large ? LargeLargeCamps : SmallLargeCamps;
            }
        }

        /// <summary>Segundos de um renascimento ao outro andando em linha reta.</summary>
        public static float BaseToBaseSeconds(ArenaSize size, float moveSpeed)
        {
            var layout = Build(size);
            return moveSpeed > 0f ? ArenaPoint.Distance(layout.SpawnBlue, layout.SpawnRed) / moveSpeed : 0f;
        }

        // ------------------------------------------------------------------ gold dos mobs

        /// <summary>Gold por segundo de todos os acampamentos e grupos soltos juntos, limpos assim que renascem.</summary>
        public static float CampGoldPerSecond(ArenaSize size, CampGoldRates rates)
        {
            return Camps(size, CampKind.Pequeno) * rates.SmallCamp + Camps(size, CampKind.Medio) * rates.MediumCamp +
                   Camps(size, CampKind.Grande) * rates.LargeCamp + RoamingGroups(size) * rates.RoamingGroup;
        }

        /// <summary>Gold de farm disponível por jogador por segundo no mapa antigo de referência (60 x 30, 1x1).</summary>
        public static float ReferenceFarmPerPlayer(CampGoldRates rates)
        {
            float total = ReferenceSmallCamps * rates.SmallCamp + ReferenceMediumCamps * rates.MediumCamp + ReferenceLargeCamps * rates.LargeCamp;
            return total / (2f * ReferencePlayersPerTeam);
        }

        /// <summary>
        /// Multiplicador do gold de cada mob de acampamento (e grupo solto) para o tamanho e o modo: deixa o gold de farm
        /// disponível por jogador igual ao do mapa de referência, então quem farma no ritmo de antes continua perto dos
        /// ~8.300 de gold em 12 min. Exceção: no 1x1 o gold é cheio (<see cref="FullMobGoldMaxPlayersPerTeam"/>). Não mexe nos multiplicadores de tempo nem no gold de abate. Guardas e chefe não entram.
        /// </summary>
        public static float MobGoldMultiplier(ArenaSize size, int playersPerTeam, CampGoldRates rates)
        {
            if (playersPerTeam < 1) playersPerTeam = 1;
            if (playersPerTeam <= FullMobGoldMaxPlayersPerTeam) return 1f;
            float perPlayer = CampGoldPerSecond(size, rates) / (2f * playersPerTeam);
            return perPlayer > 0f ? ReferenceFarmPerPlayer(rates) / perPlayer : 1f;
        }

        // ------------------------------------------------------------------ posições

        private struct Design
        {
            public float Length, Width;
            public ArenaPoint Spawn;
            /// <summary>Só a metade azul (x &lt; 0) ou o eixo central; cada ponto ganha o espelho, menos o centro exato.</summary>
            public ArenaPoint[] Mythic, Common, Small, Medium, Large, Roaming;
        }

        private static ArenaPoint P(float x, float z) => new ArenaPoint(x, z);

        /// <summary>Projeto da arena pequena em metros de 120 x 60.</summary>
        private static readonly Design SmallDesign = new Design
        {
            Length = 120f,
            Width = 60f,
            Spawn = P(-52f, 0f),
            Mythic = new[] { P(0f, 0f) },
            Common = new[] { P(-36f, 18f), P(-36f, -18f), P(-16f, 22f), P(-16f, -22f) },
            Small = new[] { P(-20f, 10f), P(-34f, 2f), P(-46f, -16f) },
            Medium = new[] { P(-8f, -16f), P(-26f, -14f) },
            Large = new[] { P(0f, 24f) },
            Roaming = new[] { P(-12f, 2f), P(-24f, -2f), P(-46f, 12f), P(-27f, -26f), P(-6f, 14f) },
        };

        /// <summary>Projeto da arena grande em metros de 160 x 80. Lojas míticas no eixo central, norte e sul.</summary>
        private static readonly Design LargeDesign = new Design
        {
            Length = 160f,
            Width = 80f,
            Spawn = P(-70f, 0f),
            Mythic = new[] { P(0f, 16f) },
            Common = new[] { P(-58f, 24f), P(-58f, -24f), P(-40f, 10f), P(-40f, -10f), P(-22f, 32f), P(-22f, -32f) },
            Small = new[] { P(-26f, 14f), P(-48f, -2f), P(-28f, -20f), P(-62f, 10f) },
            Medium = new[] { P(-12f, -26f), P(-56f, -12f), P(-36f, 32f), P(-12f, 4f) },
            Large = new[] { P(0f, 32f), P(-42f, -32f) },
            Roaming = new[] { P(-24f, 0f), P(-34f, 0f), P(-48f, 26f), P(-70f, -22f), P(-12f, 18f), P(-14f, -12f), P(-44f, -20f), P(-4f, -4f) },
        };

        /// <summary>Monta as posições da arena do tamanho pedido (lado vermelho = azul girado 180°).</summary>
        public static ArenaLayoutData Build(ArenaSize size)
        {
            var d = size == ArenaSize.Grande ? LargeDesign : SmallDesign;
            float length = Length(size), width = Width(size);
            float sx = length / d.Length, sz = width / d.Width;

            var camps = new List<CampSpot>();
            AddCamps(camps, d.Small, CampKind.Pequeno, sx, sz);
            AddCamps(camps, d.Medium, CampKind.Medio, sx, sz);
            AddCamps(camps, d.Large, CampKind.Grande, sx, sz);

            var spawn = Scale(d.Spawn, sx, sz);
            return new ArenaLayoutData
            {
                Size = size,
                Length = length,
                Width = width,
                SpawnBlue = spawn,
                SpawnRed = spawn.Mirrored,
                MythicShops = Mirror(d.Mythic, sx, sz),
                CommonShops = Mirror(d.Common, sx, sz),
                Camps = camps.ToArray(),
                RoamingGroups = Mirror(d.Roaming, sx, sz),
            };
        }

        private static ArenaPoint Scale(ArenaPoint p, float sx, float sz) => new ArenaPoint(p.X * sx, p.Z * sz);

        private static ArenaPoint[] Mirror(ArenaPoint[] half, float sx, float sz)
        {
            var list = new List<ArenaPoint>();
            foreach (var p in half)
            {
                var s = Scale(p, sx, sz);
                list.Add(s);
                if (!s.IsCenter) list.Add(s.Mirrored);
            }
            return list.ToArray();
        }

        private static void AddCamps(List<CampSpot> camps, ArenaPoint[] half, CampKind kind, float sx, float sz)
        {
            foreach (var p in Mirror(half, sx, sz)) camps.Add(new CampSpot(p, kind));
        }
    }
}
