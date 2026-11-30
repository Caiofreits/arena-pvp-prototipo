namespace Arena.Core.Data
{
    /// <summary>
    /// Nome e texto de cada passiva para a apresentação do campeão na loja e na seleção. O efeito de verdade fica no
    /// PassiveSet (camada do jogo) e os números em <see cref="PassiveRules"/>; estes textos seguem a tabela de
    /// docs/CRIAR-PERSONAGENS.md.
    /// </summary>
    public static class PassiveCatalog
    {
        private struct Entry
        {
            public string Id;
            public string Name;
            public string Description;

            public Entry(string id, string name, string description)
            {
                Id = id;
                Name = name;
                Description = description;
            }
        }

        private static readonly Entry[] Entries =
        {
            // Primeiros personagens (GDD): Torvak, Nyra e Art ficam com 3 cada (Caio, 30/11).
            new Entry("furia", "Fúria", "Abaixo de 40% de vida, +15% de dano por 5 s (recarga de 20 s)."),
            new Entry("pele_de_ferro", "Pele de Ferro", "Ao levar 3 golpes em 2 s, recebe 10% menos dano por 3 s (recarga de 15 s)."),
            new Entry("sede_de_batalha", "Sede de Batalha", "Ao abater, recupera 12% da vida máxima (recarga de 25 s)."),
            new Entry("avanco", "Avanço", "+20% de velocidade por 2 s depois de um abate ou assistência (recarga de 10 s)."),
            new Entry("sombra_imovel", "Sombra Imóvel", "Fica invisível depois de 3 s parado; o primeiro ataque saindo dela é crítico (recarga de 10 s)."),
            new Entry("instinto_de_caca", "Instinto de Caça", "Contra alvo abaixo de 50% de vida, +10% de dano por 4 s (recarga de 10 s)."),
            new Entry("eco_arcano", "Eco Arcano", "Depois de acertar 2 habilidades seguidas, a próxima causa +20% (recarga de 8 s)."),
            new Entry("escudo_de_mana", "Escudo de Mana", "Abaixo de 30% de vida, ganha um escudo de 10% da vida máxima por 3 s (recarga de 50 s)."),
            new Entry("fluxo", "Fluxo", "Acertar uma habilidade tira 1 s da recarga da outra (recarga de 3 s)."),
            // Borun (Caio, 29/11).
            new Entry("casca_milenar", "Casca Milenar", "Abaixo de 50% de vida, recebe 15% menos dano por 4 s e o corpo engrossa (recarga de 25 s)."),
            new Entry("memoria_das_eras", "Memória das Eras", "Cada golpe recebido dá +1% de redução de dano, até 6%; zera depois de 3 s sem apanhar."),

            // Passivas próprias (30/11).
            new Entry("metal_rubro", "Metal Rubro", "A cada 5º golpe básico, o martelo solta brasa em 2 m: 50 + 30% do Dano e 20% de lentidão por 1 s (recarga de 5 s)."),
            new Entry("avental_de_forja", "Avental de Forja", "Ao levar dano de habilidade ou especial, ganha escudo de 6% da vida máxima por 3 s (recarga de 16 s)."),
            new Entry("peso_na_ponta", "Peso na Ponta", "O primeiro golpe básico depois de usar uma habilidade causa +30% e faz sangrar 10% (recarga de 5 s)."),
            new Entry("corrente_de_guerra", "Corrente de Guerra", "Cada inimigo atingido pela Varredura ou pelo Ciclone dá 5% de redução de dano por 4 s, até 15% (recarga de 10 s)."),
            new Entry("sem_descanso", "Sem Descanso", "Cada golpe básico em campeão dá +4% de velocidade de ataque, até +20%; zera depois de 3 s sem golpear."),
            new Entry("segundo_folego", "Segundo Fôlego", "Ao abater ou dar assistência, as recargas das habilidades caem 3 s e ganha +15% de velocidade por 2 s (recarga de 12 s)."),
            new Entry("ressonancia", "Ressonância", "Quem é atingido pelo Salto do Sino ou pelo Eco de Bronze leva 40 + 20% do Dano a mais no próximo golpe básico, por 3 s (recarga de 6 s)."),
            new Entry("corpo_de_bronze", "Corpo de Bronze", "Ao entrar saltando (Salto do Sino ou Badalada Final), recebe 20% menos dano por 3 s (recarga de 12 s)."),
            new Entry("arremesso_medido", "Arremesso Medido", "O próximo golpe de lâmina num alvo a 4 m ou mais causa +30% (recarga de 4 s)."),
            new Entry("mensageira", "Mensageira", "Depois do Corte de Passagem, +25% de velocidade por 1,5 s (recarga de 10 s)."),
            new Entry("toxina", "Toxina", "O 3º golpe básico seguido no mesmo alvo envenena (25% do golpe em 3 s) e corta 25% da cura dele por 3 s (recarga de 4 s)."),
            new Entry("pele_de_vibora", "Pele de Víbora", "Abaixo de 40% de vida, fica invisível por 1 s e ganha +20% de velocidade; levar dano revela (recarga de 40 s)."),
            new Entry("sem_rosto", "Sem Rosto, Sem Pressa", "Acertar o mesmo campeão 3 vezes seguidas deixa o próximo golpe básico crítico (recarga de 8 s)."),
            new Entry("sentenca_cumprida", "Sentença Cumprida", "Ao abater, a Marca da Lâmina recarrega na hora e ela fica invisível por 1,5 s (recarga de 20 s)."),
            new Entry("olho_de_falcao", "Olho de Falcão", "Depois de acertar um alvo a 6 m ou mais, golpes de longe causam +15% por 3 s (recarga de 8 s)."),
            new Entry("alvo_parado", "Alvo Parado", "Acertar inimigo parado, lento ou preso tira 3 s da recarga da Investida Leve (recarga de 6 s)."),
            new Entry("cano_curto", "Cano Curto", "Golpe básico em alvo a até 2,5 m causa +20% e empurra levemente (recarga de 4 s)."),
            new Entry("polvora_de_reserva", "Pólvora de Reserva", "Abaixo de 40% de vida, a recarga do Estouro cai pela metade e ganha +15% de velocidade por 2 s (recarga de 30 s)."),
            new Entry("frio_que_prende", "Frio que Prende", "Acertar habilidade em inimigo que já está lento deixa ele preso por 0,4 s (recarga de 12 s)."),
            new Entry("veu_de_bruma", "Véu de Bruma", "Ao levar golpe básico de inimigo a até 3 m, ganha escudo de 6% da vida máxima por 3 s (recarga de 20 s)."),
            new Entry("raio_saltitante", "Raio Saltitante", "A cada 4º golpe básico, a faísca pula para outro inimigo a até 4 m com 60% do dano (recarga de 4 s)."),
            new Entry("para_raios", "Para-raios", "Abaixo de 40% de vida, solta um choque de 3 m (50 + 30% do PM) que deixa 20% mais lento por 1 s (recarga de 30 s)."),
            new Entry("tinta_fresca", "Tinta Fresca", "Runa Armada ou Página Proibida que acerta marca o alvo por 3 s: Vellum causa +12% nele (recarga de 8 s)."),
            new Entry("pergaminho_de_protecao", "Pergaminho de Proteção", "Depois de 8 s sem levar dano, ganha escudo de 6% da vida máxima por até 10 s."),
            new Entry("seiva_viva", "Seiva Viva", "Acertar habilidade em inimigo lento ou preso recupera 3% da vida máxima (recarga de 6 s)."),
            new Entry("espinhos_de_defesa", "Espinhos de Defesa", "Quem a acerta com golpe básico de perto leva 15 + 10% do PM e fica 10% mais lento por 1 s (recarga de 6 s)."),
            new Entry("luz_que_revela", "Luz que Revela", "Farol ou Feixe que acerta revela o alvo por 2 s; ele não consegue ficar invisível (recarga de 8 s)."),
            new Entry("chama_constante", "Chama Constante", "Acertar habilidade cura 3% da vida máxima (recarga de 10 s)."),
            new Entry("faro_de_sangue", "Faro de Sangue", "Acertar campeão abaixo de 50% de vida tira 3 s da recarga do Bote e dá +10% de dano por 4 s (recarga de 10 s)."),
            new Entry("fera_acuada", "Fera Acuada", "Abaixo de 50% de vida, golpes básicos curam 25% do dano causado por 4 s (recarga de 25 s)."),
            new Entry("embalo", "Embalo", "Correr 2 s seguidos dá +15% de velocidade até atacar; o primeiro golpe depois causa +30% (recarga de 8 s)."),
            new Entry("couro_de_bronze", "Couro de Bronze", "Quando o Atropelar ou o Estouro da Manada acerta, recebe 15% menos dano por 3 s (recarga de 10 s)."),
            new Entry("parede_rubra", "Parede Rubra", "Ao usar a Investida de Escudo, ganha escudo de 6% da vida máxima por 3 s (recarga de 12 s)."),
            new Entry("runa_viva", "Runa Viva", "Golpe básico em inimigo queimado pela Runa de Brasa nos últimos 3 s causa +30% (recarga de 3 s)."),
            new Entry("escudo_partido", "Escudo Partido", "Abaixo de 50% de vida, recebe 15% menos dano e aliados a até 6 m recebem 8% menos por 4 s (recarga de 25 s)."),
            new Entry("guarda_costas", "Guarda-Costas", "O Socorro dá escudo de 6% da vida dele ao aliado mais próximo a até 6 m, ou a ele mesmo, por 3 s (recarga de 12 s)."),
            new Entry("volta_da_machadinha", "Volta da Machadinha", "A Machadinha Bumerangue volta 1 s depois de acertar e causa 30% do dano de novo (recarga de 7 s)."),
            new Entry("lenhador", "Lenhador", "Cada acerto de machadinha dá 1 carga (até 5); com 5, o próximo golpe básico causa +40% e sangra 15% (recarga de 6 s)."),
            new Entry("atras_da_lanca", "Atrás da Lança", "Acertar a Lança Trovão tira 4 s da recarga do Salto até a Lança, e o próximo salto causa +20% (recarga de 8 s)."),
            new Entry("furia_da_tempestade", "Fúria da Tempestade", "Ao abater ou dar assistência, +15% de velocidade de ataque e +10% de dano por 4 s (recarga de 15 s)."),
            new Entry("brilho_remanescente", "Brilho Remanescente", "Acertar a Explosão Estelar até 3 s depois do Passo Estelar deixa o alvo 30% mais lento por 1 s e tira 2 s da recarga do Passo (recarga de 8 s)."),
            new Entry("entre_estrelas", "Entre Estrelas", "Ao surgir com o Passo Estelar ou o Colapso Estelar, recebe 20% menos dano por 1,5 s (recarga de 9 s)."),
            new Entry("mira_paciente", "Mira Paciente", "Parado por 1,5 s, o próximo tiro (básico ou Bala Sombria) causa +30% (recarga de 6 s)."),
            new Entry("silenciador", "Silenciador", "Ao terminar o Passo nas Sombras, fica invisível por 1 s; atacar revela (recarga de 14 s)."),
            new Entry("sangue_fervendo", "Sangue Fervendo", "Cada 10% de vida perdida dá +2% de dano, até +12% (recalcula a cada golpe)."),
            new Entry("transfusao", "Transfusão", "Acertar a Lâmina de Sangue em campeão recupera 3% da vida máxima (recarga de 8 s)."),
            new Entry("tres_golpes", "Três Golpes", "O 3º golpe básico seguido solta uma runa: +40% de dano nesse golpe (recarga de 3 s)."),
            new Entry("mente_calma", "Mente Calma", "Acertar habilidade dá +15% de velocidade de ataque por 3 s (recarga de 6 s)."),
            new Entry("salto_inquieto", "Salto Inquieto", "Salto de Faísca que acerta volta com 2 s de recarga, até 2 vezes seguidas; os saltos de volta causam metade do dano (recarga de 9 s)."),
            new Entry("rastro_eletrico", "Rastro Elétrico", "Andando, ganha 1 carga por segundo (até 8); o próximo golpe básico causa +5% por carga (recarga de 4 s)."),
            new Entry("runa_gravada", "Runa Gravada", "Cada golpe básico grava uma runa no alvo; a 3ª explode com 40 + 30% do PM (recarga de 6 s)."),
            new Entry("distancia_segura", "Distância Segura", "Ao levar golpe básico de perto, ganha +25% de velocidade por 1,5 s (recarga de 12 s)."),
        };

        /// <summary>Quantas passivas existem (testes e telas).</summary>
        public static int Count => Entries.Length;

        /// <summary>Id da passiva na posição <paramref name="index"/>.</summary>
        public static string IdAt(int index) => Entries[index].Id;

        public static bool Exists(string id) => IndexOf(id) >= 0;

        public static string Name(string id)
        {
            int i = IndexOf(id);
            return i >= 0 ? Entries[i].Name : id;
        }

        public static string Description(string id)
        {
            int i = IndexOf(id);
            return i >= 0 ? Entries[i].Description : "";
        }

        private static int IndexOf(string id)
        {
            for (int i = 0; i < Entries.Length; i++)
                if (Entries[i].Id == id) return i;
            return -1;
        }
    }
}
