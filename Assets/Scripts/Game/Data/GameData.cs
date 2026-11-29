using System.Collections.Generic;
using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Carrega o conteúdo de Assets/Resources/Conteudo: um arquivo por personagem em Personagens/,
    /// os itens em Itens/itens.json e um arquivo por mapa em Mapas/ (ver MapThemes).
    /// Para criar um personagem novo, basta adicionar um JSON na pasta.
    /// </summary>
    public static class GameData
    {
        public const string ContentRoot = "Conteudo/";
        public const string ChampionsFolder = ContentRoot + "Personagens";
        public const string ItemsFile = ContentRoot + "Itens/itens";
        public const string ItemIconsFolder = ContentRoot + "Itens/Icones/";
        public const string MapsFolder = ContentRoot + "Mapas";

        private static GameDatabase _cached;

        public static GameDatabase Load()
        {
            if (_cached != null) return _cached;
            var items = JsonUtility.FromJson<ItemList>(Read(ItemsFile));
            _cached = GameDatabase.Build(items, LoadChampions());
            return _cached;
        }

        private static ChampionList LoadChampions()
        {
            var files = new List<ChampionFile>();
            var abilities = new List<AbilityData>();
            foreach (var asset in Resources.LoadAll<TextAsset>(ChampionsFolder))
            {
                var file = JsonUtility.FromJson<ChampionFile>(asset.text);
                if (file == null || file.champion == null || string.IsNullOrEmpty(file.champion.id))
                {
                    // Arquivo só com habilidades (especiais.json): as especiais que qualquer personagem da classe usa.
                    if (file != null && file.abilities != null && file.abilities.Length > 0) abilities.AddRange(file.abilities);
                    else Debug.LogWarning("Arquivo de personagem ignorado (sem \"champion\"): " + asset.name);
                    continue;
                }
                files.Add(file);
            }
            files.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.champion.id, b.champion.id));

            var champions = new List<ChampionData>();
            foreach (var f in files)
            {
                champions.Add(f.champion);
                if (f.abilities != null) abilities.AddRange(f.abilities);
            }
            if (champions.Count == 0) throw new System.IO.FileNotFoundException("Nenhum personagem em Resources/" + ChampionsFolder);
            return new ChampionList { champions = champions.ToArray(), abilities = abilities.ToArray() };
        }

        private static string Read(string path)
        {
            var asset = Resources.Load<TextAsset>(path);
            if (asset == null) throw new System.IO.FileNotFoundException("Arquivo de dados não encontrado: Resources/" + path);
            return asset.text;
        }
    }
}
