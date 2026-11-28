using System.Collections.Generic;
using Arena.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Arena.EditorTools
{
    public static class ArenaMenu
    {
        private const string ScenePath = "Assets/Scenes/Prototipo1x1.unity";

        /// <summary>Cria a cena do protótipo com câmera, luz e o PrototypeBootstrap, e a coloca no build.</summary>
        [MenuItem("Arena/Criar cena do protótipo")]
        public static void CreatePrototypeScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            new GameObject("Protótipo").AddComponent<PrototypeBootstrap>();
            // Os mapas usam névoa linear. Deixar ligada na cena faz a Unity manter essa variante do shader no build do celular
            // (cor e distâncias reais são definidas por cada mapa ao carregar).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;

            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);

            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            Debug.Log("Cena do protótipo criada em " + ScenePath + ". Aperte Play para testar.");
        }
    }
}
