using System;
using GameEngine.Core.Config;
using UnityEngine;

namespace PalaceSim.Unity
{
    /// <summary>
    /// Holds references to the JSON configuration TextAssets so PalaceSimEngine loads cleanly
    /// on Android, iOS, and WebGL without relying on Directory.Exists / File.ReadAllText.
    /// Can be referenced directly in a scene or loaded asynchronously via Unity Addressables.
    /// </summary>
    [CreateAssetMenu(fileName = "PalaceGameData", menuName = "PalaceSim/Game Data Asset")]
    public sealed class PalaceGameDataAsset : ScriptableObject
    {
        [Header("Required JSON Config TextAssets")]
        [SerializeField] private TextAsset gameSettingsJson;
        [SerializeField] private TextAsset retainersJson;
        [SerializeField] private TextAsset consortsJson;
        [SerializeField] private TextAsset consortVisitsJson;
        [SerializeField] private TextAsset levelCurvesJson;
        [SerializeField] private TextAsset campaignStagesJson;

        [Header("Optional JSON Config TextAssets")]
        [SerializeField] private TextAsset gachaBannersJson;

        public GameConfigDatabase LoadDatabase()
        {
            ValidateAssigned(gameSettingsJson, nameof(gameSettingsJson));
            ValidateAssigned(retainersJson, nameof(retainersJson));
            ValidateAssigned(consortsJson, nameof(consortsJson));
            ValidateAssigned(consortVisitsJson, nameof(consortVisitsJson));
            ValidateAssigned(levelCurvesJson, nameof(levelCurvesJson));
            ValidateAssigned(campaignStagesJson, nameof(campaignStagesJson));

            return ConfigLoader.LoadFromJsonStrings(
                gameSettingsJson.text,
                retainersJson.text,
                consortsJson.text,
                consortVisitsJson.text,
                levelCurvesJson.text,
                campaignStagesJson.text,
                gachaBannersJson != null ? gachaBannersJson.text : null);
        }

        private static void ValidateAssigned(TextAsset asset, string fieldName)
        {
            if (asset == null)
            {
                throw new InvalidOperationException(
                    $"PalaceGameDataAsset is missing required TextAsset '{fieldName}'.");
            }
        }
    }
}
