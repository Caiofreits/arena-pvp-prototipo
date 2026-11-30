namespace Arena.Core.Data
{
    /// <summary>
    /// Nome e texto de cada passiva para a apresentação do campeão na loja e na seleção. O efeito de verdade fica no
    /// PassiveSet (camada do jogo); estes textos seguem a tabela de docs/CRIAR-PERSONAGENS.md.
    /// </summary>
    public static class PassiveCatalog
    {
        public static string Name(string id)
        {
            switch (id)
            {
                case "furia": return "Fúria";
                case "pele_de_ferro": return "Pele de Ferro";
                case "sede_de_batalha": return "Sede de Batalha";
                case "avanco": return "Avanço";
                case "sombra_imovel": return "Sombra Imóvel";
                case "instinto_de_caca": return "Instinto de Caça";
                case "eco_arcano": return "Eco Arcano";
                case "escudo_de_mana": return "Escudo de Mana";
                case "fluxo": return "Fluxo";
                case "casca_milenar": return "Casca Milenar";
                case "memoria_das_eras": return "Memória das Eras";
                default: return id;
            }
        }

        public static string Description(string id)
        {
            switch (id)
            {
                case "furia": return "Abaixo de 40% de vida, +15% de dano por 5 s (recarga de 20 s).";
                case "pele_de_ferro": return "Ao levar 3 golpes em 2 s, recebe 10% menos dano por 3 s (recarga de 15 s).";
                case "sede_de_batalha": return "Ao abater, recupera 12% da vida máxima (recarga de 25 s).";
                case "avanco": return "+20% de velocidade por 2 s depois de um abate ou assistência (recarga de 10 s).";
                case "sombra_imovel": return "Fica invisível depois de 3 s parado; o primeiro ataque saindo dela é crítico (recarga de 10 s).";
                case "instinto_de_caca": return "Contra alvo abaixo de 50% de vida, +10% de dano por 4 s (recarga de 10 s).";
                case "eco_arcano": return "Depois de acertar 2 habilidades seguidas, a próxima causa +20% (recarga de 8 s).";
                case "escudo_de_mana": return "Abaixo de 30% de vida, ganha um escudo de 10% da vida máxima por 3 s (recarga de 50 s).";
                case "fluxo": return "Acertar uma habilidade tira 1 s da recarga da outra (recarga de 3 s).";
                case "casca_milenar": return "Abaixo de 50% de vida, recebe 15% menos dano por 4 s e o corpo engrossa (recarga de 25 s).";
                case "memoria_das_eras": return "Cada golpe recebido dá +1% de redução de dano, até 6%; zera depois de 3 s sem apanhar.";
                default: return "";
            }
        }
    }
}
