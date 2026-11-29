using Arena.Core.Data;
using Arena.Core.Mobs;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Mobs de cada mapa, lidos de Resources/Conteudo/Mobs/mobs.json: números por papel (combatente, conjurador,
    /// elite, elite reforçado, chefe) e, por mapa, nome, efeito e modelo de cada espécie.
    /// <see cref="CurrentMap"/> é trocado quando o cenário do mapa é montado.
    /// </summary>
    public static class MobCatalog
    {
        public const string FilePath = GameData.ContentRoot + "Mobs/mobs";

        private static MobsFileData _file;

        /// <summary>Id do mapa atual (o mesmo de Conteudo/Mapas).</summary>
        public static string CurrentMap = "";

        public static MobsFileData File
        {
            get
            {
                if (_file == null) _file = Load();
                return _file;
            }
        }

        public static MobRoleData Stats(MobRole role) => MobCampRules.Stats(File, role);
        public static MobSpeciesData Species(MobRole role) => MobCampRules.Species(File, CurrentMap, role);

        private static MobsFileData Load()
        {
            var asset = Resources.Load<TextAsset>(FilePath);
            if (asset == null)
            {
                Debug.LogWarning("Arquivo de mobs não encontrado em Resources/" + FilePath + "; mobs usam o visual simples.");
                return new MobsFileData();
            }
            return JsonUtility.FromJson<MobsFileData>(asset.text) ?? new MobsFileData();
        }
    }
}
