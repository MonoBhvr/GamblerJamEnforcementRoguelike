using System.Collections.Generic;
using Enforcement.LayeredTerrain;
using UnityEditor;
using UnityEngine;

namespace Enforcement.LayeredTerrain.EditorTools
{
    public sealed class TerrainDesignerWindow : EditorWindow
    {
        private enum Tab
        {
            Polygon,
            Preview
        }

        private const float SidebarWidth = 300f;

        [SerializeField] private LayeredTerrainDefinition definition;
        [SerializeField] private int selectedLayer;
        [SerializeField] private Tab tab = Tab.Polygon;
        [SerializeField] private bool snap = true;
        [SerializeField] private float snapSize = 0.5f;
        [SerializeField] private bool textureFoldout = true;
        [SerializeField] private float wallThickness = 0.4f;
        [SerializeField] private float offsetAmount = 0.5f;
        [System.NonSerialized] private TerrainPolygonEditor polygonEditor = new();
        [System.NonSerialized] private TerrainPreviewView previewView = new();

        private Vector2 inspectorScroll;
        private Vector2 listScroll;
        private bool rebuildQueued;

        private static readonly string[] ToolLabels = { "편집 V", "점 P", "자유곡선 B", "사각 U", "타원 O", "이동 G", "크기 S", "회전 R" };
        private static readonly float[] SnapPresets = { 0.1f, 0.25f, 0.5f, 1f, 2f };

        [MenuItem("Tools/Layered Terrain Designer")]
        private static void Open()
        {
            var window = GetWindow<TerrainDesignerWindow>("Layered Terrain");
            window.minSize = new Vector2(980f, 560f);
            window.Show();
        }

        public static void OpenFor(LayeredTerrainDefinition target)
        {
            var window = GetWindow<TerrainDesignerWindow>("Layered Terrain");
            window.minSize = new Vector2(980f, 560f);
            window.definition = target;
            window.selectedLayer = 0;
            window.polygonEditor.ClearSelection();
            window.polygonEditor.SelectPolygon(0);
            window.FrameAll();
            window.Show();
        }

        private void OnEnable()
        {
            wantsMouseMove = true;
            minSize = new Vector2(980f, 560f);
            polygonEditor ??= new TerrainPolygonEditor();
            previewView ??= new TerrainPreviewView();
            polygonEditor.host = this;
            polygonEditor.changed = OnTerrainChanged;
            polygonEditor.liveChanged = OnTerrainLiveChanged;
            Undo.undoRedoPerformed += OnUndoRedo;
            if (!definition)
            {
                var selected = Selection.activeGameObject;
                if (selected && selected.TryGetComponent<LayeredTerrain>(out var terrain))
                    definition = terrain.definition;
            }
            ClampSelection();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            previewView?.Dispose();
        }

        private void OnUndoRedo()
        {
            polygonEditor.ClearSelection();
            ClampSelection();
            OnTerrainChanged();
        }

        private void ClampSelection()
        {
            if (definition && definition.Count > 0)
                selectedLayer = Mathf.Clamp(selectedLayer, 0, definition.Count - 1);
            else
                selectedLayer = 0;
        }

        private void FrameAll()
        {
            if (!definition)
                return;
            polygonEditor.Frame(definition.ComputeBounds());
            previewView.Frame(definition);
        }

        private TerrainLayer SelectedLayer =>
            definition && selectedLayer >= 0 && selectedLayer < definition.Count ? definition[selectedLayer] : null;

        private void OnGUI()
        {
            DrawToolbar();
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawSidebar();
                DrawMain();
            }
            DrawStatusBar();
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUI.BeginChangeCheck();
                definition = (LayeredTerrainDefinition)EditorGUILayout.ObjectField(definition,
                    typeof(LayeredTerrainDefinition), false, GUILayout.Width(240f));
                if (EditorGUI.EndChangeCheck())
                {
                    selectedLayer = 0;
                    polygonEditor.ClearSelection();
                    polygonEditor.SelectPolygon(0);
                    FrameAll();
                }
                if (GUILayout.Button("새 정의", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                    CreateDefinition();
                if (GUILayout.Button("씬에 배치", EditorStyles.toolbarButton, GUILayout.Width(70f)))
                    PlaceInScene();
                if (GUILayout.Button("씬 다시 생성", EditorStyles.toolbarButton, GUILayout.Width(80f)))
                    RebuildSceneObjects();
                if (GUILayout.Button("전체 보기", EditorStyles.toolbarButton, GUILayout.Width(66f)))
                    FrameAll();
                GUILayout.FlexibleSpace();
                tab = (Tab)GUILayout.Toolbar((int)tab, new[] { "폴리곤 편집", "3D 미리보기" },
                    EditorStyles.toolbarButton, GUILayout.Width(200f));
            }
        }

        private void DrawSidebar()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(SidebarWidth)))
            {
                DrawLayerHeader();
                DrawLayerList();
                inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll, GUILayout.ExpandHeight(true));
                DrawLayerInspector();
                EditorGUILayout.EndScrollView();
                DrawGlobalFields();
            }
        }

        private void DrawLayerHeader()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("층", EditorStyles.boldLabel, GUILayout.Width(24f));
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(!definition))
                {
                    if (GUILayout.Button(new GUIContent("추가", "위에 새 층 추가 (아래층 모양 복사)"),
                            EditorStyles.toolbarButton))
                        AddLayer();
                    if (GUILayout.Button(new GUIContent("복제", "선택한 층 복제"), EditorStyles.toolbarButton))
                        DuplicateLayer();
                    if (GUILayout.Button(new GUIContent("삭제", "선택한 층 삭제"), EditorStyles.toolbarButton))
                        DeleteLayer();
                    if (GUILayout.Button(new GUIContent("▲", "층 순서 위로"), EditorStyles.toolbarButton,
                            GUILayout.Width(24f)))
                        MoveLayer(-1);
                    if (GUILayout.Button(new GUIContent("▼", "층 순서 아래로"), EditorStyles.toolbarButton,
                            GUILayout.Width(24f)))
                        MoveLayer(1);
                }
            }
        }

        private void DrawLayerList()
        {
            int count = definition ? definition.Count : 0;
            float height = Mathf.Clamp(count * 22f + 6f, 50f, 190f);
            listScroll = EditorGUILayout.BeginScrollView(listScroll, EditorStyles.helpBox, GUILayout.Height(height));
            for (int i = 0; i < count; i++)
            {
                var layer = definition[i];
                if (layer == null)
                    continue;
                var row = GUILayoutUtility.GetRect(10f, 22f, GUILayout.ExpandWidth(true));
                bool active = i == selectedLayer;
                if (active)
                    EditorGUI.DrawRect(row, new Color(0.24f, 0.4f, 0.62f, 0.55f));
                else if (row.Contains(Event.current.mousePosition))
                    EditorGUI.DrawRect(row, new Color(1f, 1f, 1f, 0.06f));

                var toggleRect = new Rect(row.x + 3f, row.y + 3f, 16f, 16f);
                EditorGUI.BeginChangeCheck();
                bool visible = GUI.Toggle(toggleRect, layer.visible, GUIContent.none);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(definition, "Toggle Terrain Layer");
                    layer.visible = visible;
                    EditorUtility.SetDirty(definition);
                    OnTerrainChanged();
                }
                if (GUI.Button(new Rect(row.x + 22f, row.y, row.width - 22f, row.height), GUIContent.none,
                        GUIStyle.none))
                {
                    selectedLayer = i;
                    polygonEditor.SelectPolygon(0);
                    GUI.FocusControl(null);
                }
                EditorGUI.DrawRect(new Rect(row.x + 26f, row.y + 5f, 12f, 12f), layer.color);
                var label = new GUIStyle(EditorStyles.label);
                label.normal.textColor = layer.visible ? (active ? Color.white : label.normal.textColor)
                    : new Color(0.55f, 0.55f, 0.55f);
                layer.EnsurePolygons();
                GUI.Label(new Rect(row.x + 44f, row.y + 2f, row.width - 120f, 18f), $"{i}  {layer.name}", label);
                var info = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };
                GUI.Label(new Rect(row.xMax - 80f, row.y + 2f, 76f, 18f),
                    $"{layer.height:0.##}m · {layer.polygons.Count}", info);
            }
            if (count == 0)
                EditorGUILayout.LabelField(definition ? "층이 없습니다" : "지형 정의를 선택하세요", EditorStyles.centeredGreyMiniLabel);
            EditorGUILayout.EndScrollView();
        }

        private void DrawLayerInspector()
        {
            var layer = SelectedLayer;
            if (layer == null)
                return;
            EditorGUILayout.Space(4f);
            EditorGUIUtility.labelWidth = 70f;
            EditorGUI.BeginChangeCheck();
            var newName = EditorGUILayout.TextField("이름", layer.name);
            var newHeight = EditorGUILayout.FloatField("높이", layer.height);
            var newThickness = EditorGUILayout.FloatField("두께", layer.thickness);
            var newColor = EditorGUILayout.ColorField("색", layer.color);
            bool newVisible = EditorGUILayout.Toggle("표시", layer.visible);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(definition, "Edit Terrain Layer");
                layer.name = newName;
                layer.height = newHeight;
                layer.thickness = Mathf.Max(0f, newThickness);
                layer.color = newColor;
                layer.visible = newVisible;
                EditorUtility.SetDirty(definition);
                OnTerrainChanged();
            }
            EditorGUIUtility.labelWidth = 0f;

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("아래층에 맞춤", "두께를 아래층 윗면까지로 맞춤"), EditorStyles.miniButton))
                    FitThicknessToLower();
                if (GUILayout.Button(new GUIContent("높이 일괄", "모든 층 높이를 바닥 + 간격 × 순서로 재설정"),
                        EditorStyles.miniButton))
                    ApplyUniformHeights();
                if (GUILayout.Button(new GUIContent("두께 일괄", "선택 층의 두께를 모든 층에 적용"), EditorStyles.miniButton))
                    ApplyThickness();
            }

            float lower = definition.LowerTop(selectedLayer, definition.BaseElevation);
            layer.EnsurePolygons();
            EditorGUILayout.HelpBox(
                $"폴리곤 {layer.polygons.Count} · 점 {layer.TotalPoints()} · 면적 {layer.TotalArea():0.##}\n" +
                $"아래층 {lower:0.##} · 바닥 {layer.SlabBottom(lower, definition.BaseElevation):0.##}",
                MessageType.None);
            DrawLayerTextureFields(layer);
        }

        private void DrawGlobalFields()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUIUtility.labelWidth = 70f;
                using (new EditorGUI.DisabledScope(!definition))
                {
                    EditorGUI.BeginChangeCheck();
                    float baseElevation = EditorGUILayout.FloatField("바닥 높이", definition ? definition.BaseElevation : 0f);
                    float layerStep = EditorGUILayout.FloatField("층 간격", definition ? definition.LayerStep : 1f);
                    if (EditorGUI.EndChangeCheck() && definition)
                    {
                        Undo.RecordObject(definition, "Edit Terrain Elevation");
                        definition.BaseElevation = baseElevation;
                        definition.LayerStep = layerStep;
                        EditorUtility.SetDirty(definition);
                        OnTerrainChanged();
                    }
                }
                EditorGUIUtility.labelWidth = 0f;
            }
        }

        private void DrawMain()
        {
            using (new EditorGUILayout.VerticalScope())
            {
                if (tab == Tab.Polygon)
                {
                    DrawToolStrip();
                    DrawOperationStrip();
                }
                else
                {
                    DrawPreviewStrip();
                }
                var rect = GUILayoutUtility.GetRect(10f, 10f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                if (tab == Tab.Polygon)
                {
                    polygonEditor.snap = snap;
                    polygonEditor.snapSize = Mathf.Max(0.01f, snapSize);
                    polygonEditor.Draw(rect, definition, ref selectedLayer);
                }
                else
                {
                    previewView.Draw(rect, definition, this);
                }
            }
        }

        private void DrawToolStrip()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                var newTool = (TerrainTool)GUILayout.Toolbar((int)polygonEditor.tool, ToolLabels,
                    EditorStyles.toolbarButton, GUILayout.Width(470f));
                polygonEditor.SetTool(newTool);
                GUILayout.Space(10f);
                snap = GUILayout.Toggle(snap, "스냅", EditorStyles.toolbarButton, GUILayout.Width(40f));
                snapSize = Mathf.Max(0.01f, EditorGUILayout.FloatField(snapSize, EditorStyles.toolbarTextField,
                    GUILayout.Width(40f)));
                int preset = EditorGUILayout.Popup(-1, PresetLabels(), EditorStyles.toolbarDropDown,
                    GUILayout.Width(18f));
                if (preset >= 0)
                    snapSize = SnapPresets[preset];
                if (polygonEditor.tool == TerrainTool.Freehand)
                {
                    GUILayout.Label("정밀도", EditorStyles.miniLabel, GUILayout.Width(40f));
                    polygonEditor.freehandDetail = GUILayout.HorizontalSlider(polygonEditor.freehandDetail, 2f, 40f,
                        GUILayout.Width(70f));
                }
                else if (polygonEditor.tool == TerrainTool.Ellipse)
                {
                    GUILayout.Label("분할", EditorStyles.miniLabel, GUILayout.Width(28f));
                    polygonEditor.ellipseSegments = Mathf.Clamp(EditorGUILayout.IntField(polygonEditor.ellipseSegments,
                        EditorStyles.toolbarTextField, GUILayout.Width(32f)), 6, 128);
                }
                GUILayout.FlexibleSpace();
                polygonEditor.showFill =GUILayout.Toggle(polygonEditor.showFill, "채우기",
                    EditorStyles.toolbarButton, GUILayout.Width(52f));
                polygonEditor.showLengths = GUILayout.Toggle(polygonEditor.showLengths, "길이",
                    EditorStyles.toolbarButton, GUILayout.Width(38f));
                polygonEditor.showGrid = GUILayout.Toggle(polygonEditor.showGrid, "격자",
                    EditorStyles.toolbarButton, GUILayout.Width(38f));
                polygonEditor.showOtherLayers = GUILayout.Toggle(polygonEditor.showOtherLayers, "다른 층",
                    EditorStyles.toolbarButton, GUILayout.Width(52f));
            }
        }

        private static string[] presetLabels;

        private static string[] PresetLabels()
        {
            if (presetLabels != null)
                return presetLabels;
            presetLabels = new string[SnapPresets.Length];
            for (int i = 0; i < SnapPresets.Length; i++)
                presetLabels[i] = SnapPresets[i].ToString("0.##") + " m";
            return presetLabels;
        }

        private void DrawOperationStrip()
        {
            var layer = SelectedLayer;
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(layer == null))
                {
                    if (GUILayout.Button(new GUIContent("+ 사각형", "화면 중앙에 사각형 폴리곤 추가"), EditorStyles.miniButton))
                        polygonEditor.AddRectangle();
                    if (GUILayout.Button(new GUIContent("복제", "Ctrl+D"), EditorStyles.miniButton))
                        polygonEditor.DuplicatePolygon();
                    if (GUILayout.Button(new GUIContent("삭제", "Delete"), EditorStyles.miniButton))
                        polygonEditor.DeleteSelection();
                    GUILayout.Space(6f);
                    if (GUILayout.Button(new GUIContent("좌우 반전", "선택 점(없으면 폴리곤) 좌우 반전"), EditorStyles.miniButton))
                        polygonEditor.Flip(true);
                    if (GUILayout.Button(new GUIContent("상하 반전", "선택 점(없으면 폴리곤) 상하 반전"), EditorStyles.miniButton))
                        polygonEditor.Flip(false);
                    if (GUILayout.Button(new GUIContent("↺ 90°", "반시계 90도 회전"), EditorStyles.miniButton))
                        polygonEditor.RotateQuarter(false);
                    if (GUILayout.Button(new GUIContent("↻ 90°", "시계 90도 회전"), EditorStyles.miniButton))
                        polygonEditor.RotateQuarter(true);
                    if (GUILayout.Button(new GUIContent("격자 정렬", "선택 점(없으면 폴리곤)을 스냅 격자에 맞춤"), EditorStyles.miniButton))
                        polygonEditor.SnapToGrid();
                    if (GUILayout.Button(new GUIContent("전체 선택", "Ctrl+A"), EditorStyles.miniButton))
                        polygonEditor.SelectAllVertices();
                    GUILayout.Space(6f);
                    GUILayout.Label("벽 두께", EditorStyles.miniLabel, GUILayout.Width(40f));
                    wallThickness = Mathf.Max(0.02f, EditorGUILayout.FloatField(wallThickness, GUILayout.Width(40f)));
                    if (GUILayout.Button(new GUIContent("테두리 벽 층",
                            "선택한 층의 테두리를 따라 일정 두께의 띠로 새 층(한 단계 위)을 생성"), EditorStyles.miniButton))
                        CreateBorderWallLayer();
                }
                GUILayout.Space(6f);
                using (new EditorGUI.DisabledScope(layer == null))
                {
                    if (GUILayout.Button(new GUIContent("단순화", "점을 줄여 거친 폴리곤으로 만듦"), EditorStyles.miniButton))
                        polygonEditor.Simplify();
                    if (GUILayout.Button(new GUIContent("둥글게", "모서리를 깎아 부드럽게 (점 2배)"), EditorStyles.miniButton))
                        polygonEditor.Smooth();
                    offsetAmount = Mathf.Max(0.05f, EditorGUILayout.FloatField(offsetAmount, GUILayout.Width(36f)));
                    if (GUILayout.Button(new GUIContent("확장", "폴리곤을 바깥으로 넓힘"), EditorStyles.miniButton))
                        polygonEditor.Offset(offsetAmount);
                    if (GUILayout.Button(new GUIContent("축소", "폴리곤을 안쪽으로 줄임"), EditorStyles.miniButton))
                        polygonEditor.Offset(-offsetAmount);
                }
                GUILayout.FlexibleSpace();
                if (layer != null)
                {
                    layer.EnsurePolygons();
                    int count = layer.polygons.Count;
                    if (count > 1)
                    {
                        if (GUILayout.Button("◀", EditorStyles.miniButton, GUILayout.Width(24f)))
                            polygonEditor.CyclePolygon(-1);
                        if (GUILayout.Button("▶", EditorStyles.miniButton, GUILayout.Width(24f)))
                            polygonEditor.CyclePolygon(1);
                    }
                    if (GUILayout.Button(new GUIContent("선택 보기", "F"), EditorStyles.miniButton))
                        polygonEditor.FrameSelection(definition);
                }
            }
        }

        private void DrawPreviewStrip()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("카메라", EditorStyles.miniLabel, GUILayout.Width(44f));
                previewView.navigation = (TerrainPreviewView.Navigation)GUILayout.Toolbar(
                    (int)previewView.navigation, new[] { "궤도", "씬" }, EditorStyles.toolbarButton,
                    GUILayout.Width(110f));
                if (GUILayout.Button("프레이밍", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                    previewView.Frame(definition);
                GUILayout.FlexibleSpace();
            }
        }

        private void DrawStatusBar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(tab == Tab.Polygon ? polygonEditor.HelpText : "미리보기: 층간 높이차와 전체 형상을 확인",
                    EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (tab == Tab.Polygon)
                    GUILayout.Label("MMB/RMB/Alt+LMB 이동 · 휠 확대 · F 선택 보기 · Shift+F 전체 보기", EditorStyles.miniLabel);
            }
        }

        private void DrawLayerTextureFields(TerrainLayer layer)
        {
            layer.textures ??= new TerrainTextureSettings();
            var textures = layer.textures;
            textures.sprites ??= new List<Sprite>();
            int spriteCount = 0;
            for (int i = 0; i < textures.sprites.Count; i++)
                if (textures.sprites[i])
                    spriteCount++;
            using (new EditorGUILayout.HorizontalScope())
            {
                textureFoldout = EditorGUILayout.Foldout(textureFoldout, $"텍스처 · 스프라이트 {spriteCount}", true);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("+ 스프라이트", EditorStyles.miniButton, GUILayout.Width(80f)))
                {
                    Undo.RecordObject(definition, "Add Terrain Sprite");
                    textures.sprites.Add(null);
                    textureFoldout = true;
                    EditorUtility.SetDirty(definition);
                    OnTerrainChanged();
                }
            }
            if (!textureFoldout)
                return;
            EditorGUIUtility.labelWidth = 70f;
            for (int i = 0; i < textures.sprites.Count; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    var sprite = (Sprite)EditorGUILayout.ObjectField("스프라이트 " + (i + 1), textures.sprites[i],
                        typeof(Sprite), false);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(definition, "Set Terrain Sprite");
                        textures.sprites[i] = sprite;
                        EditorUtility.SetDirty(definition);
                        OnTerrainChanged();
                    }
                    if (GUILayout.Button("×", EditorStyles.miniButton, GUILayout.Width(22f)))
                    {
                        Undo.RecordObject(definition, "Remove Terrain Sprite");
                        textures.sprites.RemoveAt(i);
                        EditorUtility.SetDirty(definition);
                        OnTerrainChanged();
                        break;
                    }
                }
            }
            EditorGUI.BeginChangeCheck();
            var tileSize = EditorGUILayout.Vector2Field("타일 크기", textures.tileSize);
            var offset = EditorGUILayout.Vector2Field("오프셋", textures.offset);
            var seed = EditorGUILayout.IntField("랜덤 시드", Mathf.Max(0, textures.seed));
            var flipVariation = EditorGUILayout.Toggle("타일 뒤집기", textures.flipVariation);
            var fitSidePanels = EditorGUILayout.Toggle("벽면 무늬 맞춤", textures.fitSidePanels);
            var usePanelTopColor = EditorGUILayout.Toggle("윗면에 상단 테두리 색 사용", textures.usePanelTopColor);
            var smooth = EditorGUILayout.Toggle("부드러운 샘플", textures.smooth);
            var alphaCutoff = EditorGUILayout.Slider("알파 컷", textures.alphaCutoff, 0f, 1f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(definition, "Edit Terrain Textures");
                textures.tileSize = new Vector2(Mathf.Max(0.01f, tileSize.x), Mathf.Max(0.01f, tileSize.y));
                textures.offset = offset;
                textures.seed = Mathf.Max(0, seed);
                textures.flipVariation = flipVariation;
                textures.fitSidePanels = fitSidePanels;
                textures.usePanelTopColor = usePanelTopColor;
                textures.smooth = smooth;
                textures.alphaCutoff = alphaCutoff;
                EditorUtility.SetDirty(definition);
                OnTerrainChanged();
            }
            EditorGUIUtility.labelWidth = 0f;
        }

        private void AddLayer()
        {
            if (!definition)
                return;
            Undo.RecordObject(definition, "Add Terrain Layer");
            definition.AddLayer();
            selectedLayer = definition.Count - 1;
            polygonEditor.ClearSelection();
            polygonEditor.SelectPolygon(0);
            EditorUtility.SetDirty(definition);
            OnTerrainChanged();
        }

        private void DuplicateLayer()
        {
            var source = SelectedLayer;
            if (source == null)
                return;
            Undo.RecordObject(definition, "Duplicate Terrain Layer");
            var clone = source.Clone();
            clone.name += " copy";
            clone.height += definition.LayerStep;
            definition.InsertLayer(selectedLayer + 1, clone);
            selectedLayer++;
            polygonEditor.ClearSelection();
            polygonEditor.SelectPolygon(0);
            EditorUtility.SetDirty(definition);
            OnTerrainChanged();
        }

        private void CreateBorderWallLayer()
        {
            if (SelectedLayer == null)
                return;
            Undo.RecordObject(definition, "Create Border Wall Layer");
            var wall = definition.InsertBorderWallLayer(selectedLayer, wallThickness);
            if (wall == null)
            {
                ShowNotification(new GUIContent("테두리 벽을 만들 폴리곤이 없습니다."));
                return;
            }
            selectedLayer++;
            polygonEditor.ClearSelection();
            polygonEditor.SelectPolygon(0);
            EditorUtility.SetDirty(definition);
            OnTerrainChanged();
        }

        private void DeleteLayer()
        {
            if (SelectedLayer == null)
                return;
            if (!EditorUtility.DisplayDialog("층 삭제", $"'{SelectedLayer.name}' 층을 삭제할까요? (Ctrl+Z로 되돌릴 수 있음)",
                    "삭제", "취소"))
                return;
            Undo.RecordObject(definition, "Delete Terrain Layer");
            definition.RemoveLayer(selectedLayer);
            ClampSelection();
            polygonEditor.ClearSelection();
            polygonEditor.SelectPolygon(0);
            EditorUtility.SetDirty(definition);
            OnTerrainChanged();
        }

        private void MoveLayer(int delta)
        {
            if (!definition)
                return;
            int target = selectedLayer + delta;
            if (target < 0 || target >= definition.Count)
                return;
            Undo.RecordObject(definition, "Reorder Terrain Layer");
            definition.MoveLayer(selectedLayer, target);
            selectedLayer = target;
            polygonEditor.ClearSelection();
            EditorUtility.SetDirty(definition);
            OnTerrainChanged();
        }

        private void ApplyUniformHeights()
        {
            if (!definition)
                return;
            Undo.RecordObject(definition, "Apply Terrain Heights");
            definition.ApplyUniformHeights();
            EditorUtility.SetDirty(definition);
            OnTerrainChanged();
        }

        private void FitThicknessToLower()
        {
            var layer = SelectedLayer;
            if (layer == null)
                return;
            float lower = definition.LowerTop(selectedLayer, definition.BaseElevation);
            Undo.RecordObject(definition, "Fit Terrain Thickness");
            layer.thickness = Mathf.Max(0.01f, layer.height - lower);
            EditorUtility.SetDirty(definition);
            OnTerrainChanged();
        }

        private void ApplyThickness()
        {
            var source = SelectedLayer;
            if (source == null)
                return;
            float thickness = source.thickness;
            Undo.RecordObject(definition, "Apply Terrain Thickness");
            for (int i = 0; i < definition.Count; i++)
                if (definition[i] != null)
                    definition[i].thickness = thickness;
            EditorUtility.SetDirty(definition);
            OnTerrainChanged();
        }

        private void OnTerrainLiveChanged()
        {
            previewView.MarkDirty();
            Repaint();
        }

        private void OnTerrainChanged()
        {
            previewView.MarkDirty();
            Repaint();
            if (rebuildQueued)
                return;
            rebuildQueued = true;
            EditorApplication.delayCall += RebuildSceneObjects;
        }

        private void RebuildSceneObjects()
        {
            rebuildQueued = false;
            if (!definition)
                return;
            var all = Object.FindObjectsByType<LayeredTerrain>(FindObjectsSortMode.None);
            foreach (var terrain in all)
                if (terrain && terrain.definition == definition)
                    terrain.Rebuild();
            SceneView.RepaintAll();
        }

        private void CreateDefinition()
        {
            string path = EditorUtility.SaveFilePanelInProject("새 지형 정의", "TerrainDefinition", "asset",
                "지형 정의를 저장할 위치를 선택하세요.", "Assets");
            if (string.IsNullOrEmpty(path))
                return;
            var asset = CreateInstance<LayeredTerrainDefinition>();
            asset.Ensure();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            definition = asset;
            selectedLayer = 0;
            polygonEditor.ClearSelection();
            polygonEditor.SelectPolygon(0);
            FrameAll();
            Selection.activeObject = asset;
        }

        private void PlaceInScene()
        {
            if (!definition)
                return;
            var go = new GameObject("Layered Terrain");
            var terrain = go.AddComponent<LayeredTerrain>();
            terrain.definition = definition;
            terrain.Rebuild();
            Undo.RegisterCreatedObjectUndo(go, "Create Layered Terrain");
            Selection.activeGameObject = go;
            SceneView.RepaintAll();
        }
    }
}
