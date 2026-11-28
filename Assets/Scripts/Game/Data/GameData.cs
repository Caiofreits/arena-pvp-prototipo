using Arena.Core.Data;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>Carrega os JSON de Assets/Resources/Data. Para balancear, edite os JSON e rode de novo.</summary>
    public static class GameData
    {
        private static GameDatabase _cached;

        public static GameDatabase Load()
        {
            if (_cached != null) return _cached;
            var items = JsonUtility.FromJson<ItemList>(Read("Data/items"));
            var champions = JsonUtility.FromJson<ChampionList>(Read("Data/champions"));
            _cached = GameDatabase.Build(items, champions);
            return _cached;
        }

        private static string Read(string path)
        {
            var asset = Resources.Load<TextAsset>(path);
            if (asset == null) throw new System.IO.FileNotFoundException("Arquivo de dados não encontrado: Resources/" + path);
            return asset.text;
        }
    }
}
