using System.Collections.Generic;
using System.Reflection;
using DigitalTrees.Sim;
using DigitalTrees.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DigitalTrees.ViewEditor
{
    public static class ParamsTabBaker
    {
        [MenuItem("DigitalTrees/Params tab: bake")]
        static void BakeAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Params tab: в Play запекать нельзя."); return; }
            var tabs = Object.FindObjectsByType<ParamsTab>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (tabs.Length == 0) { Debug.LogWarning("Params tab: ParamsTab не найден в открытых сценах."); return; }
            foreach (var t in tabs) Bake(t);
        }

        public static void Bake(ParamsTab tab)
        {
            var so = new SerializedObject(tab);
            var sectionPrefab = so.FindProperty("sectionPrefab").objectReferenceValue as ParamSection;
            var rowPrefab = so.FindProperty("rowPrefab").objectReferenceValue as ParamRow;
            var root = so.FindProperty("contentRoot").objectReferenceValue as RectTransform;
            if (sectionPrefab == null || rowPrefab == null || root == null)
            {
                Debug.LogError("Params tab: заполните sectionPrefab, rowPrefab и contentRoot у ParamsTab.", tab);
                return;
            }

            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);

            // секции в порядке первого появления в SimParams, поля внутри секции в порядке объявления
            var order = new List<string>();
            var bySection = new Dictionary<string, List<(FieldInfo, ParamAttribute)>>();
            foreach (FieldInfo f in typeof(SimParams).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var a = (ParamAttribute)System.Attribute.GetCustomAttribute(f, typeof(ParamAttribute));
                if (a == null) continue;
                List<(FieldInfo, ParamAttribute)> list;
                if (!bySection.TryGetValue(a.Section, out list)) { list = new List<(FieldInfo, ParamAttribute)>(); bySection[a.Section] = list; order.Add(a.Section); }
                list.Add((f, a));
            }

            var sections = new List<ParamSection>();
            var rows = new List<ParamRow>();
            foreach (string name in order)
            {
                ParamSection sec = Spawn(sectionPrefab, root);
                sec.Bake(name);
                foreach (var (f, a) in bySection[name])
                {
                    ParamRow row = Spawn(rowPrefab, sec.Content);
                    row.Bake(f, a);
                    rows.Add(row);
                }
                sec.Finish();
                sections.Add(sec);
            }

            SetArray(so.FindProperty("sections"), sections.ToArray());
            SetArray(so.FindProperty("rows"), rows.ToArray());
            so.FindProperty("signature").intValue = ParamsTab.Signature();
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(tab.gameObject.scene);
            Debug.Log("Params tab: запечено секций " + sections.Count + ", строк " + rows.Count + ". Сохраните сцену (Ctrl+S).", tab);
        }

        /// Object.Instantiate по ассету префаба даёт обычный объект без связи с префабом; на случай связи распаковываем.
        static T Spawn<T>(T prefab, Transform parent) where T : Component
        {
            T inst = Object.Instantiate(prefab, parent, false);
            if (PrefabUtility.IsOutermostPrefabInstanceRoot(inst.gameObject))
                PrefabUtility.UnpackPrefabInstance(inst.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            return inst;
        }

        static void SetArray(SerializedProperty p, Object[] items)
        {
            p.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }

    [CustomEditor(typeof(ParamsTab))]
    sealed class ParamsTabEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Bake params tab")) ParamsTabBaker.Bake((ParamsTab)target);
        }
    }
}