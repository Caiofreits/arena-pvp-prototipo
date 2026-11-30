using System;

namespace Arena.Core
{
    /// <summary>
    /// Números das passivas próprias de cada campeão (proposta de 30/11, doc "Passivas próprias dos campeões").
    /// Duas por campeão: uma de luta (classe principal) e uma de identidade (tema e kit). O efeito é aplicado no
    /// PassiveSet (camada do jogo); aqui ficam só os números e as contas puras, com teste.
    /// "Dano" e "PM" seguem o Dano e o Poder mágico dos itens, como nas habilidades.
    /// </summary>
    public static class PassiveRules
    {
        public static class Gorvan
        {
            /// <summary>Metal Rubro: o 4º golpe básico solta brasa em volta do alvo.</summary>
            public const int MetalRubroHits = 5;
            public const float MetalRubroRadius = 2f;
            public const float MetalRubroBase = 50f;
            public const float MetalRubroRatio = 0.3f;
            public const float MetalRubroSlow = 0.2f;
            public const float MetalRubroSlowSeconds = 1f;
            public const float MetalRubroCooldown = 5f;

            /// <summary>Avental de Forja: escudo ao levar dano de habilidade ou especial.</summary>
            public const float AventalShield = 0.06f;
            public const float AventalSeconds = 3f;
            public const float AventalCooldown = 16f;
        }

        public static class Ulla
        {
            /// <summary>Peso na Ponta: primeiro básico depois de usar uma habilidade.</summary>
            public const float PesoBonus = 0.30f;
            public const float PesoBleed = 0.10f;
            public const float PesoCooldown = 5f;
            /// <summary>Quanto tempo o Peso na Ponta espera o básico depois da habilidade.</summary>
            public const float PesoWindow = 4f;

            /// <summary>Corrente de Guerra: redução por inimigo atingido pela Varredura ou pelo Ciclone.</summary>
            public const float CorrentePerEnemy = 0.05f;
            public const int CorrenteMaxStacks = 3;
            public const float CorrenteSeconds = 4f;
            public const float CorrenteCooldown = 10f;
            /// <summary>Golpes do mesmo lançamento (o Ciclone gira por 1,5 s) ainda contam depois da primeira carga.</summary>
            public const float CorrenteWindow = 1.6f;

            public static float CorrenteReduction(int stacks) => CorrentePerEnemy * Math.Min(Math.Max(0, stacks), CorrenteMaxStacks);
        }

        public static class Kesh
        {
            /// <summary>Sem Descanso: velocidade de ataque por golpe básico em campeão (+4% por golpe, até +20%).</summary>
            public const float SemDescansoPerStack = 0.04f;
            public const int SemDescansoMaxStacks = 5;
            public const float SemDescansoReset = 3f;

            /// <summary>Segundo Fôlego: ao abater ou dar assistência.</summary>
            public const float FolegoCooldownCut = 3f;
            public const float FolegoSpeed = 0.15f;
            public const float FolegoSeconds = 2f;
            public const float FolegoCooldown = 12f;

            public static float AttackSpeed(int stacks) => SemDescansoPerStack * Math.Min(Math.Max(0, stacks), SemDescansoMaxStacks);
        }

        public static class Hask
        {
            /// <summary>Ressonância: alvo do Salto do Sino ou do Eco de Bronze leva dano extra no próximo básico.</summary>
            public const float RessonanciaSeconds = 3f;
            public const float RessonanciaBase = 40f;
            public const float RessonanciaRatio = 0.2f;
            public const float RessonanciaCooldown = 6f;

            /// <summary>Corpo de Bronze: ao entrar saltando.</summary>
            public const float BronzeReduction = 0.20f;
            public const float BronzeSeconds = 3f;
            public const float BronzeCooldown = 12f;
        }

        public static class Iska
        {
            /// <summary>Arremesso Medido: golpe de lâmina num alvo a 4 m ou mais.</summary>
            public const float MedidoMinDistance = 4f;
            public const float MedidoBonus = 0.30f;
            public const float MedidoCooldown = 4f;

            /// <summary>Mensageira: depois do Corte de Passagem.</summary>
            public const float MensageiraSpeed = 0.25f;
            public const float MensageiraSeconds = 1.5f;
            public const float MensageiraCooldown = 10f;
        }

        public static class Tavi
        {
            /// <summary>Toxina: 3º básico seguido no mesmo alvo.</summary>
            public const int ToxinaHits = 3;
            public const float ToxinaBleed = 0.25f;
            public const float ToxinaAntiHeal = 0.25f;
            public const float ToxinaAntiHealSeconds = 3f;
            public const float ToxinaCooldown = 4f;

            /// <summary>Pele de Víbora: some por um instante com pouca vida.</summary>
            public const float ViboraHealthFraction = 0.4f;
            public const float ViboraInvisibleSeconds = 1f;
            public const float ViboraSpeed = 0.20f;
            public const float ViboraCooldown = 40f;
        }

        public static class Seln
        {
            /// <summary>Sem Rosto, Sem Pressa: 3 acertos seguidos no mesmo campeão deixam o próximo básico crítico.</summary>
            public const int SemRostoHits = 3;
            public const float SemRostoCooldown = 8f;

            /// <summary>Sentença Cumprida: ao abater.</summary>
            public const float SentencaInvisibleSeconds = 1.5f;
            public const float SentencaCooldown = 20f;
        }

        public static class Kaela
        {
            /// <summary>Olho de Falcão: depois do primeiro acerto de longe, golpes de longe causam mais.</summary>
            public const float FalcaoMinDistance = 6f;
            public const float FalcaoBonus = 0.15f;
            public const float FalcaoSeconds = 3f;
            public const float FalcaoCooldown = 8f;

            /// <summary>Alvo Parado: acertar alvo parado, lento ou preso adianta a Investida Leve.</summary>
            public const float ParadoStillSeconds = 0.5f;
            public const float ParadoCooldownCut = 3f;
            public const float ParadoCooldown = 6f;
        }

        public static class Dorrin
        {
            /// <summary>Cano Curto: básico de perto.</summary>
            public const float CanoMaxDistance = 2.5f;
            public const float CanoBonus = 0.20f;
            public const float CanoPush = 1f;
            public const float CanoCooldown = 4f;

            /// <summary>Pólvora de Reserva: com pouca vida a recarga do Estouro cai pela metade.</summary>
            public const float ReservaHealthFraction = 0.4f;
            public const float ReservaCooldownCut = 0.5f;
            public const float ReservaSpeed = 0.15f;
            public const float ReservaSeconds = 2f;
            public const float ReservaCooldown = 30f;
        }

        public static class Maelis
        {
            /// <summary>Frio que Prende: habilidade em inimigo que já está lento prende.</summary>
            public const float FrioRootSeconds = 0.4f;
            public const float FrioCooldown = 12f;

            /// <summary>Véu de Bruma: escudo ao levar básico de perto.</summary>
            public const float VeuMaxDistance = 3f;
            public const float VeuShield = 0.06f;
            public const float VeuSeconds = 3f;
            public const float VeuCooldown = 20f;
        }

        public static class Oduya
        {
            /// <summary>Raio Saltitante: o 4º básico pula para outro inimigo perto do alvo.</summary>
            public const int SaltoHits = 4;
            public const float SaltoRadius = 4f;
            public const float SaltoDamageFraction = 0.6f;
            public const float SaltoCooldown = 4f;

            /// <summary>Para-raios: choque em volta ao cair com pouca vida.</summary>
            public const float ParaRaiosHealthFraction = 0.4f;
            public const float ParaRaiosRadius = 3f;
            public const float ParaRaiosBase = 50f;
            public const float ParaRaiosRatio = 0.3f;
            public const float ParaRaiosSlow = 0.2f;
            public const float ParaRaiosSlowSeconds = 1f;
            public const float ParaRaiosCooldown = 30f;
        }

        public static class Vellum
        {
            /// <summary>Tinta Fresca: runa que acerta marca o alvo.</summary>
            public const float TintaSeconds = 3f;
            public const float TintaBonus = 0.12f;
            public const float TintaCooldown = 8f;

            /// <summary>Pergaminho de Proteção: escudo depois de um tempo sem levar dano.</summary>
            public const float PergaminhoQuietSeconds = 8f;
            public const float PergaminhoShield = 0.06f;
            public const float PergaminhoSeconds = 10f;
        }

        public static class Merra
        {
            /// <summary>Seiva Viva: habilidade em inimigo lento ou preso cura.</summary>
            public const float SeivaHeal = 0.03f;
            public const float SeivaCooldown = 6f;

            /// <summary>Espinhos de Defesa: devolve dano a quem bate de perto.</summary>
            public const float EspinhosMaxDistance = 3f;
            public const float EspinhosBase = 15f;
            public const float EspinhosRatio = 0.1f;
            public const float EspinhosSlow = 0.1f;
            public const float EspinhosSlowSeconds = 1f;
            public const float EspinhosCooldown = 6f;
        }

        public static class Auren
        {
            /// <summary>Luz que Revela: Farol ou Feixe revela o alvo.</summary>
            public const float RevelaSeconds = 2f;
            public const float RevelaCooldown = 8f;

            /// <summary>Chama Constante: acertar habilidade cura.</summary>
            public const float ChamaHeal = 0.03f;
            public const float ChamaCooldown = 10f;
        }

        public static class Kaarn
        {
            /// <summary>Faro de Sangue: acertar campeão ferido adianta o Bote.</summary>
            public const float FaroHealthFraction = 0.5f;
            public const float FaroCooldownCut = 3f;
            public const float FaroBonus = 0.10f;
            public const float FaroSeconds = 4f;
            public const float FaroCooldown = 10f;

            /// <summary>Fera Acuada: com pouca vida, básicos curam parte do dano.</summary>
            public const float FeraHealthFraction = 0.5f;
            public const float FeraLifesteal = 0.25f;
            public const float FeraSeconds = 4f;
            public const float FeraCooldown = 25f;
        }

        public static class Ammon
        {
            /// <summary>Embalo: correr sem parar dá velocidade e fortalece o primeiro golpe.</summary>
            public const float EmbaloRunSeconds = 2f;
            public const float EmbaloSpeed = 0.15f;
            public const float EmbaloBonus = 0.30f;
            public const float EmbaloCooldown = 8f;
            /// <summary>O embalo some se ele não atacar nesse tempo.</summary>
            public const float EmbaloMaxSeconds = 6f;

            /// <summary>Couro de Bronze: atropelar dá redução de dano.</summary>
            public const float CouroReduction = 0.15f;
            public const float CouroSeconds = 3f;
            public const float CouroCooldown = 10f;
        }

        public static class Hrolda
        {
            /// <summary>Parede Rubra: escudo ao usar a Investida de Escudo.</summary>
            public const float ParedeShield = 0.06f;
            public const float ParedeSeconds = 3f;
            public const float ParedeCooldown = 12f;

            /// <summary>Runa Viva: básico em quem a Runa de Brasa queimou há pouco.</summary>
            public const float RunaMarkSeconds = 3f;
            public const float RunaBonus = 0.30f;
            public const float RunaCooldown = 3f;
        }

        public static class Taddeo
        {
            /// <summary>Escudo Partido: com pouca vida protege a si e aos aliados perto.</summary>
            public const float PartidoHealthFraction = 0.5f;
            public const float PartidoSelfReduction = 0.15f;
            public const float PartidoAllyReduction = 0.08f;
            public const float PartidoAllyRadius = 6f;
            public const float PartidoSeconds = 4f;
            public const float PartidoCooldown = 25f;

            /// <summary>Guarda-Costas: o Socorro dá escudo ao aliado mais perto (ou a ele, se estiver sozinho).</summary>
            public const float GuardaShield = 0.06f;
            public const float GuardaRadius = 6f;
            public const float GuardaSeconds = 3f;
            public const float GuardaCooldown = 12f;
        }

        public static class Lusk
        {
            /// <summary>Volta da Machadinha: a Machadinha Bumerangue acerta de novo na volta.</summary>
            public const float VoltaDelay = 1f;
            public const float VoltaDamageFraction = 0.3f;
            public const float VoltaCooldown = 7f;

            /// <summary>Lenhador: cargas por acerto de machadinha.</summary>
            public const int LenhadorMaxStacks = 5;
            public const float LenhadorBonus = 0.40f;
            public const float LenhadorBleed = 0.15f;
            public const float LenhadorReset = 5f;
            public const float LenhadorCooldown = 6f;
        }

        public static class Gruk
        {
            /// <summary>Atrás da Lança: acertar a Lança Trovão adianta e fortalece o salto.</summary>
            public const float LancaCooldownCut = 4f;
            public const float LancaBonus = 0.20f;
            public const float LancaCooldown = 8f;

            /// <summary>Fúria da Tempestade: ao abater ou dar assistência.</summary>
            public const float FuriaAttackSpeed = 0.15f;
            public const float FuriaBonus = 0.10f;
            public const float FuriaSeconds = 4f;
            public const float FuriaCooldown = 15f;
        }

        public static class Zerith
        {
            /// <summary>Brilho Remanescente: Passo Estelar e Explosão Estelar em seguida.</summary>
            public const float BrilhoWindow = 3f;
            public const float BrilhoSlow = 0.3f;
            public const float BrilhoSlowSeconds = 1f;
            public const float BrilhoCooldownCut = 2f;
            public const float BrilhoCooldown = 8f;

            /// <summary>Entre Estrelas: ao surgir com o Passo Estelar ou o Colapso Estelar.</summary>
            public const float EstrelasReduction = 0.20f;
            public const float EstrelasSeconds = 1.5f;
            public const float EstrelasCooldown = 9f;
        }

        public static class Fenn
        {
            /// <summary>Mira Paciente: parado um tempo, o próximo tiro causa mais.</summary>
            public const float MiraStillSeconds = 1.5f;
            public const float MiraBonus = 0.30f;
            public const float MiraCooldown = 6f;

            /// <summary>Silenciador: some por um instante depois do Passo nas Sombras.</summary>
            public const float SilenciadorSeconds = 1f;
            public const float SilenciadorCooldown = 14f;
        }

        public static class Thessa
        {
            /// <summary>Sangue Fervendo: +2% de dano a cada 10% de vida perdida, até +12%.</summary>
            public const float FervendoPerStep = 0.02f;
            public const float FervendoStep = 0.10f;
            public const float FervendoMax = 0.12f;

            /// <summary>Transfusão: Lâmina de Sangue em campeão devolve vida.</summary>
            public const float TransfusaoHeal = 0.03f;
            public const float TransfusaoCooldown = 8f;

            public static float FervendoBonus(float healthFraction)
            {
                float lost = 1f - Math.Min(1f, Math.Max(0f, healthFraction));
                // Pequena folga para 0,3 virar 3 degraus mesmo com erro de ponto flutuante.
                int steps = (int)Math.Floor(lost / FervendoStep + 0.0001f);
                return Math.Min(FervendoMax, steps * FervendoPerStep);
            }
        }

        public static class Olwen
        {
            /// <summary>Três Golpes: o 3º básico seguido solta uma runa.</summary>
            public const int TresGolpesHits = 3;
            public const float TresGolpesBonus = 0.40f;
            public const float TresGolpesCooldown = 3f;
            /// <summary>A sequência acaba se ele ficar esse tempo sem acertar um básico.</summary>
            public const float TresGolpesReset = 3f;

            /// <summary>Mente Calma: acertar habilidade dá velocidade de ataque.</summary>
            public const float MenteAttackSpeed = 0.15f;
            public const float MenteSeconds = 3f;
            public const float MenteCooldown = 6f;
        }

        public static class Nim
        {
            /// <summary>Salto Inquieto: o Salto de Faísca que acerta volta rápido, até 2 vezes (3 saltos no ciclo).</summary>
            public const float InquietoRecast = 2f;
            public const int InquietoMaxResets = 2;
            public const float InquietoCooldown = 9f;
            /// <summary>Os saltos de volta causam metade do dano: a graça é a mobilidade.</summary>
            public const float InquietoRecastPenalty = 0.5f;
            /// <summary>Tempo para usar o salto de volta depois que ele recarrega.</summary>
            public const float InquietoRecastWindow = 3f;

            /// <summary>Rastro Elétrico: 1 carga por segundo andando, +5% por carga no próximo básico, até 8 cargas.</summary>
            public const float RastroPerCharge = 0.05f;
            public const int RastroMaxCharges = 8;
            public const float RastroCooldown = 4f;

            public static float RastroBonus(float charges)
            {
                int whole = (int)Math.Floor(Math.Min(Math.Max(0f, charges), RastroMaxCharges));
                return whole * RastroPerCharge;
            }
        }

        public static class Ilsa
        {
            /// <summary>Runa Gravada: a 3ª runa no mesmo alvo explode.</summary>
            public const int RunaHits = 3;
            public const float RunaBase = 40f;
            public const float RunaRatio = 0.3f;
            public const float RunaCooldown = 6f;
            public const float RunaReset = 4f;

            /// <summary>Distância Segura: velocidade ao levar golpe de perto.</summary>
            public const float DistanciaMaxDistance = 3f;
            public const float DistanciaSpeed = 0.25f;
            public const float DistanciaSeconds = 1.5f;
            public const float DistanciaCooldown = 12f;
        }

        /// <summary>
        /// Contador de golpes seguidos no mesmo alvo (Toxina, Sem Rosto, Runa Gravada): trocar de alvo recomeça em 1.
        /// </summary>
        public static int NextStreak(int current, bool sameTarget) => sameTarget ? current + 1 : 1;
    }
}
