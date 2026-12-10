using Enforcement.HybridLighting;
using Enforcement.LayeredTerrain;
using UnityEditor;
using UnityEngine;

namespace Enforcement.LayeredTerrain.EditorTools
{
    [CustomEditor(typeof(LayeredTerrain))]
    public sealed class LayeredTerrainEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var terrain = (LayeredTerrain)target;
            DrawDefaultInspector();
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("지형 다시 생성"))
                {
                    terrain.Rebuild();
                    SceneView.RepaintAll();
                }
                if (GUILayout.Button("정의 편집"))
                    TerrainDesignerWindow.OpenFor(terrain.definition);
            }
            EditorGUILayout.LabelField($"층 {terrain.BuiltLayerCount} · 오클루더 {terrain.BuiltOccluderCount}",
                EditorStyles.miniLabel);
            var world = terrain.GetComponentInParent<HybridWorld>();
            if (!world)
            {
                EditorGUILayout.HelpBox("상위에 HybridWorld가 없습니다. URP 실시간 그림자로 렌더링되며 하이브리드 가시성에는 참여하지 않습니다.",
                    MessageType.Info);
                return;
            }
            if (!world.useHybridLighting)
            {
                EditorGUILayout.HelpBox("HybridWorld의 하이브리드 라이팅이 꺼져 있어 URP 실시간 그림자를 사용합니다.",
                    MessageType.Info);
                return;
            }
            EditorGUILayout.HelpBox("지형의 하이브리드 그림자는 동적 차폐 경로에 바로 반영됩니다. " +
                "Shadow Visibility에서 Full 또는 Dynamic Only를 선택하세요.", MessageType.Info);
        }
    }
}
