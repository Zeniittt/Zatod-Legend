using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Zatod.Heroes;

namespace Zatod.Editor
{
    public sealed partial class GameEditorWindow
    {
        [SerializeField] bool summonTab;
        [SerializeField] string summonSource, summonJson;
        SummonDefinition summonDraft;
        bool SummonDirty => summonDraft != null && JsonUtility.ToJson(summonDraft) != JsonUtility.ToJson(JsonUtility.FromJson<SummonDefinition>(summonSource));
        [MenuItem("GameEditor/Summon")]
        public static void OpenSummon()
        {
            var w = GetWindow<GameEditorWindow>(); w.progressionTab = w.mapsTab = w.campaignTab = false;
            w.summonTab = true; w.titleContent = new GUIContent("GameEditor"); w.CreateGUI(); w.Show();
        }
        void LoadSummon(bool force = false)
        {
            if (force || string.IsNullOrEmpty(summonJson) || !hasUnsavedChanges)
            { summonSource = File.ReadAllText(SummonDataJson.AssetPath); summonJson = summonSource; }
            summonDraft = JsonUtility.FromJson<SummonDefinition>(summonJson);
        }
        void DrawSummon(VisualElement parent)
        {
            var page = new ScrollView { name = "page-Summon" }; parent.Add(page);
            page.Add(new Label(SummonDataJson.AssetPath));
            page.Add(new HelpBox("Common Portal only. Base weights are before hard guarantees; no soft pity. Hero cycle 0-10, three-star limit 80, wishlist unlock 50. Changes affect future server loads, never saved rewards. No player grants are made here.", HelpBoxMessageType.Info));
            DrawObject(page, summonDraft);
            page.Add(Button("Validate summon pool", "validate-summon", () => Guard(() =>
            { var c = new SummonCatalog(summonDraft, new HeroCatalog(draft)); SetStatus("VALID SUMMON / " + c.Key); })));
        }
    }
}
