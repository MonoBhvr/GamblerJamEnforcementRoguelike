using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Enforcement.LayeredTerrain.EditorTools
{
    public enum TerrainTool
    {
        Edit,
        Draw,
        Freehand,
        Rectangle,
        Ellipse,
        Move,
        Scale,
        Rotate
    }

    public sealed class TerrainPolygonEditor
    {
        private enum DragKind
        {
            None,
            Pan,
            Move,
            Scale,
            Rotate,
            Box,
            Freehand,
            Shape
        }

        private const float MinZoom = 1f;
        private const float MaxZoom = 400f;
        private const float HandleSize = 8f;
        private const float VertexHitRadius = 10f;
        private const float EdgeHitRadius = 7f;
        private const float CloseRadius = 12f;
        private const float DragThreshold = 3f;

        private static readonly Color Background = new Color(0.15f, 0.16f, 0.18f);
        private static readonly Color SelectedOutline = new Color(1f, 0.85f, 0.32f);
        private static readonly Color HandleColor = new Color(0.33f, 0.85f, 0.42f);
        private static readonly Color HandleSelected = new Color(1f, 0.62f, 0.15f);
        private static readonly Color InsertColor = new Color(0.45f, 0.75f, 1f);
        private static readonly Color RemoveColor = new Color(0.95f, 0.3f, 0.25f);
        private static readonly Color DrawColor = new Color(0.4f, 0.8f, 1f);

        public Vector2 pan;
        public float zoom = 26f;
        public bool snap = true;
        public float snapSize = 0.5f;
        public float gridSize = 1f;
        public int selectedPolygon;
        public TerrainTool tool = TerrainTool.Edit;
        public bool showFill = true;
        public bool showLengths = true;
        public bool showGrid = true;
        public bool showOtherLayers = true;
        public float freehandDetail = 8f;
        public int ellipseSegments = 24;
        public EditorWindow host;
        public System.Action changed;
        public System.Action liveChanged;
        public readonly HashSet<int> selectedVertices = new();
        private int lastLayer = -1;

        private LayeredTerrainDefinition def;
        private int layerIndex;
        private bool initialized;
        private Vector2 viewSize = new Vector2(640f, 420f);

        private DragKind drag;
        private int dragButton;
        private bool dragMoved;
        private bool dragUndo;
        private bool boxAdditive;
        private Vector2 dragStartScreen;
        private Vector2 dragStartWorld;
        private Vector2 dragAnchor;
        private Vector2 dragPivot;
        private float dragStartAngle;
        private float dragStartDistance;
        private Vector2 boxEnd;
        private string transformLabel;
        private readonly List<int> dragIndices = new();
        private readonly List<Vector2> dragOrigins = new();

        private readonly List<Vector2> drawPoints = new();
        private readonly List<Vector2> freehandPoints = new();
        private readonly List<Vector2> shapeBuffer = new();
        private readonly List<int> targetBuffer = new();
        private readonly List<int> triangleBuffer = new();
        private readonly List<int> orderBuffer = new();

        private int hotVertex = -1;
        private int hotEdge = -1;
        private int hoverLayer = -1;
        private int hoverPolygon = -1;
        private Vector2 insertPoint;
        private Vector2 mouseWorld;
        private bool mouseInside;
        private GUIStyle chipStyle;
        private Vector2 canvasOrigin;
        private Rect viewRect;

        public string StatusText
        {
            get
            {
                string coords = mouseInside ? $"X {mouseWorld.x:0.00}   Y {mouseWorld.y:0.00}" : string.Empty;
                return coords;
            }
        }

        public string HelpText
        {
            get
            {
                switch (tool)
                {
                    case TerrainTool.Draw:
                        return "클릭 점 추가 · 첫 점/더블클릭/Enter 완성 · 우클릭/Backspace 마지막 점 취소 · Esc 취소";
                    case TerrainTool.Freehand:
                        return "드래그로 닫힌 곡선을 그리면 놓을 때 자동으로 폴리곤으로 변환 · 정밀도는 '자유곡선 정밀도'";
                    case TerrainTool.Rectangle:
                        return "드래그로 사각형 · Shift 정사각형 · Ctrl 중심에서 확장";
                    case TerrainTool.Ellipse:
                        return "드래그로 타원 · Shift 원 · Ctrl 중심에서 확장";
                    case TerrainTool.Move:
                        return "드래그 이동 (선택 점이 있으면 점만) · Shift 축 고정 · 방향키 미세 이동";
                    case TerrainTool.Scale:
                        return "드래그로 중심 기준 확대/축소 · Shift 0.1 단위";
                    case TerrainTool.Rotate:
                        return "드래그로 중심 기준 회전 · Shift 15° 단위";
                    default:
                        return "점 드래그 이동 · Shift 다중 선택 · 빈 곳 드래그 박스 선택 · 면 드래그 폴리곤 이동 · " +
                            "Ctrl+변 점 추가 · Ctrl+점 삭제";
                }
            }
        }

        public bool IsDrawing => drawPoints.Count > 0;

        private bool IsCreateTool => tool == TerrainTool.Draw || tool == TerrainTool.Freehand ||
            tool == TerrainTool.Rectangle || tool == TerrainTool.Ellipse;

        public void SetTool(TerrainTool value)
        {
            if (tool == value)
                return;
            tool = value;
            drawPoints.Clear();
            freehandPoints.Clear();
            host?.Repaint();
        }

        public void ClearSelection()
        {
            selectedVertices.Clear();
            drawPoints.Clear();
            freehandPoints.Clear();
            drag = DragKind.None;
        }

        public void SelectPolygon(int index)
        {
            if (selectedPolygon != index)
                selectedVertices.Clear();
            selectedPolygon = Mathf.Max(0, index);
        }

        public void Frame(Bounds bounds)
        {
            initialized = true;
            pan = new Vector2(bounds.center.x, bounds.center.z);
            ApplyFit(bounds.size.x, bounds.size.z);
        }

        public void FrameSelection(LayeredTerrainDefinition definition)
        {
            if (definition == null)
                return;
            def = definition;
            var polygon = ActivePolygonOf(definition);
            if (polygon?.points == null || polygon.points.Count == 0)
            {
                Frame(definition.ComputeBounds());
                return;
            }
            var rect = PolygonUtility.Bounds(polygon.points);
            initialized = true;
            pan = rect.center;
            ApplyFit(rect.width, rect.height);
        }

        private TerrainPolygon ActivePolygonOf(LayeredTerrainDefinition definition)
        {
            int count = definition.Count;
            if (count == 0)
                return null;
            var layer = definition[Mathf.Clamp(layerIndex, 0, count - 1)];
            if (layer?.polygons == null || selectedPolygon < 0 || selectedPolygon >= layer.polygons.Count)
                return null;
            return layer.polygons[selectedPolygon];
        }

        private void ApplyFit(float width, float height)
        {
            float w = Mathf.Max(1f, width);
            float h = Mathf.Max(1f, height);
            zoom = Mathf.Clamp(Mathf.Min(viewSize.x / w, viewSize.y / h) * 0.7f, MinZoom, MaxZoom);
        }

        private TerrainLayer ActiveLayer => def != null && def.Count > 0 ? def[layerIndex] : null;

        private TerrainPolygon ActivePolygon
        {
            get
            {
                var layer = ActiveLayer;
                if (layer?.polygons == null || selectedPolygon < 0 || selectedPolygon >= layer.polygons.Count)
                    return null;
                return layer.polygons[selectedPolygon];
            }
        }

        private bool ActionPressed => Event.current.control || Event.current.command;

        public void Draw(Rect rect, LayeredTerrainDefinition definition, ref int selectedLayer)
        {
            if (definition == null)
            {
                EditorGUI.LabelField(rect, "지형 정의를 선택하세요.", Centered());
                return;
            }
            if (definition.Count == 0)
            {
                EditorGUI.LabelField(rect, "층이 없습니다. '층 추가'를 눌러주세요.", Centered());
                return;
            }
            def = definition;
            viewRect = rect;
            layerIndex = Mathf.Clamp(selectedLayer, 0, definition.Count - 1);
            if (rect.width > 40f && rect.height > 40f)
                viewSize = rect.size;
            if (!initialized)
                Frame(definition.ComputeBounds());
            if (lastLayer != layerIndex)
            {
                lastLayer = layerIndex;
            }

            int id =GUIUtility.GetControlID(FocusType.Keyboard);
            var type = Event.current.GetTypeForControl(id);
            if (type != EventType.Layout)
            {
                Normalize();
                UpdateHover(rect);
                ProcessEvent(rect, id, type);
            }
            selectedLayer = layerIndex;
            if (type == EventType.Repaint)
                Paint(rect);
        }

        private void Normalize()
        {
            var layer = ActiveLayer;
            if (layer == null)
                return;
            layer.EnsurePolygons();
            selectedPolygon = layer.polygons.Count == 0 ? 0 : Mathf.Clamp(selectedPolygon, 0, layer.polygons.Count - 1);
            if (selectedVertices.Count == 0)
                return;
            var polygon = ActivePolygon;
            int count = polygon?.points?.Count ?? 0;
            selectedVertices.RemoveWhere(i => i < 0 || i >= count);
        }

        private void UpdateHover(Rect rect)
        {
            var e = Event.current;
            mouseInside = rect.Contains(e.mousePosition);
            mouseWorld = WorldAt(rect, e.mousePosition);
            if (drag != DragKind.None)
                return;
            hotVertex = -1;
            hotEdge = -1;
            hoverLayer = -1;
            hoverPolygon = -1;
            if (!mouseInside)
                return;
            var mouse = e.mousePosition;
            var polygon = ActivePolygon;
            if (tool == TerrainTool.Edit && polygon?.points != null)
            {
                float best = VertexHitRadius;
                for (int i = 0; i < polygon.points.Count; i++)
                {
                    float distance = (ToScreen(rect, polygon.points[i]) - mouse).magnitude;
                    if (distance < best)
                    {
                        best = distance;
                        hotVertex = i;
                    }
                }
                if (hotVertex >= 0)
                    return;
                if (ActionPressed)
                {
                    float edgeBest = EdgeHitRadius;
                    for (int i = 0; i < polygon.points.Count; i++)
                    {
                        var a = ToScreen(rect, polygon.points[i]);
                        var b = ToScreen(rect, polygon.points[(i + 1) % polygon.points.Count]);
                        var projected = ClosestOnSegment(a, b, mouse);
                        float distance = (projected - mouse).magnitude;
                        if (distance >= edgeBest)
                            continue;
                        edgeBest = distance;
                        hotEdge = i;
                        insertPoint = Snap(WorldAt(rect, projected));
                    }
                    if (hotEdge >= 0)
                        return;
                }
            }
            if (!IsCreateTool)
                PickPolygon(mouseWorld, out hoverLayer, out hoverPolygon);
        }

        private void PickPolygon(Vector2 world, out int pickedLayer, out int pickedPolygon)
        {
            pickedLayer = -1;
            pickedPolygon = -1;
            var active = ActiveLayer;
            if (active?.polygons != null)
            {
                if (selectedPolygon >= 0 && selectedPolygon < active.polygons.Count &&
                    PolygonContains(active.polygons[selectedPolygon], world))
                {
                    pickedLayer = layerIndex;
                    pickedPolygon = selectedPolygon;
                    return;
                }
                for (int n = active.polygons.Count - 1; n >= 0; n--)
                    if (PolygonContains(active.polygons[n], world))
                    {
                        pickedLayer = layerIndex;
                        pickedPolygon = n;
                        return;
                    }
            }
            if (!showOtherLayers)
                return;
            float bestHeight = float.MinValue;
            for (int i = 0; i < def.Count; i++)
            {
                var layer = def[i];
                if (i == layerIndex || layer?.polygons == null || !layer.visible || layer.height < bestHeight)
                    continue;
                for (int n = layer.polygons.Count - 1; n >= 0; n--)
                    if (PolygonContains(layer.polygons[n], world))
                    {
                        pickedLayer = i;
                        pickedPolygon = n;
                        bestHeight = layer.height;
                        break;
                    }
            }
        }

        private static bool PolygonContains(TerrainPolygon polygon, Vector2 world)
        {
            return polygon?.points != null && polygon.points.Count >= 3 &&
                PolygonUtility.Contains(polygon.points, world);
        }

        private void ProcessEvent(Rect rect, int id, EventType type)
        {
            var e = Event.current;
            switch (type)
            {
                case EventType.MouseDown:
                    if (!rect.Contains(e.mousePosition) || GUIUtility.hotControl != 0)
                        return;
                    GUIUtility.keyboardControl = id;
                    OnMouseDown(rect, id, e);
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != id)
                        return;
                    OnMouseDrag(e);
                    e.Use();
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != id)
                        return;
                    OnMouseUp(rect, e);
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;
                case EventType.MouseMove:
                    if (rect.Contains(e.mousePosition) && host)
                        host.Repaint();
                    break;
                case EventType.ScrollWheel:
                    if (!rect.Contains(e.mousePosition))
                        return;
                    var pivot = WorldAt(rect, e.mousePosition);
                    zoom = Mathf.Clamp(zoom * Mathf.Pow(1.1f, -e.delta.y), MinZoom, MaxZoom);
                    pan += pivot - WorldAt(rect, e.mousePosition);
                    e.Use();
                    break;
                case EventType.KeyDown:
                    OnKeyDown(e);
                    break;
            }
        }

        private void BeginDrag(int id, DragKind kind, Event e)
        {
            GUIUtility.hotControl = id;
            drag = kind;
            dragButton = e.button;
            dragMoved = false;
            dragUndo = false;
            dragStartScreen = e.mousePosition;
            dragStartWorld = mouseWorld;
            transformLabel = null;
        }

        private void OnMouseDown(Rect rect, int id, Event e)
        {
            if (e.button == 1 || e.button == 2 || (e.button == 0 && e.alt))
            {
                BeginDrag(id, DragKind.Pan, e);
                e.Use();
                return;
            }
            if (e.button != 0)
                return;
            var layer = ActiveLayer;
            var polygon = ActivePolygon;
            if (tool == TerrainTool.Draw)
            {
                if (e.clickCount >= 2)
                {
                    FinishDrawing();
                }
                else if (drawPoints.Count >= 3 &&
                    (ToScreen(rect, drawPoints[0]) - e.mousePosition).magnitude <= CloseRadius)
                {
                    FinishDrawing();
                }
                else
                {
                    var point = Snap(mouseWorld);
                    if (drawPoints.Count == 0 || (drawPoints[drawPoints.Count - 1] - point).sqrMagnitude > 1e-6f)
                        drawPoints.Add(point);
                }
                e.Use();
                RepaintHost();
                return;
            }
            if (tool == TerrainTool.Freehand)
            {
                BeginDrag(id, DragKind.Freehand, e);
                freehandPoints.Clear();
                freehandPoints.Add(mouseWorld);
                e.Use();
                RepaintHost();
                return;
            }
            if (tool == TerrainTool.Rectangle || tool == TerrainTool.Ellipse)
            {
                BeginDrag(id, DragKind.Shape, e);
                e.Use();
                RepaintHost();
                return;
            }
            if (tool == TerrainTool.Edit)
            {
                if (ActionPressed)
                {
                    if (hotVertex >= 0 && polygon?.points != null)
                    {
                        if (polygon.points.Count > 3)
                        {
                            Undo.RecordObject(def, "Remove Terrain Vertex");
                            polygon.points.RemoveAt(hotVertex);
                            selectedVertices.Clear();
                            Commit();
                        }
                    }
                    else if (hotEdge >= 0 && polygon?.points != null)
                    {
                        Undo.RecordObject(def, "Insert Terrain Vertex");
                        polygon.points.Insert(hotEdge + 1, insertPoint);
                        selectedVertices.Clear();
                        selectedVertices.Add(hotEdge + 1);
                        Commit();
                        BeginDrag(id, DragKind.Move, e);
                        dragUndo = true;
                        CaptureTarget(polygon.points[hotEdge + 1]);
                    }
                    e.Use();
                    return;
                }
                if (hotVertex >= 0 && polygon?.points != null)
                {
                    if (e.shift)
                    {
                        if (!selectedVertices.Remove(hotVertex))
                            selectedVertices.Add(hotVertex);
                    }
                    else if (!selectedVertices.Contains(hotVertex))
                    {
                        selectedVertices.Clear();
                        selectedVertices.Add(hotVertex);
                    }
                    BeginDrag(id, DragKind.Move, e);
                    if (selectedVertices.Contains(hotVertex))
                        CaptureTarget(polygon.points[hotVertex]);
                    else
                        drag = DragKind.None;
                    if (drag == DragKind.None)
                        GUIUtility.hotControl = 0;
                    e.Use();
                    RepaintHost();
                    return;
                }
                if (hoverPolygon >= 0)
                {
                    SelectHovered();
                    selectedVertices.Clear();
                    BeginDrag(id, DragKind.Move, e);
                    CaptureTarget(null);
                    e.Use();
                    RepaintHost();
                    return;
                }
                BeginDrag(id, DragKind.Box, e);
                boxAdditive = e.shift;
                boxEnd = e.mousePosition;
                if (!boxAdditive)
                    selectedVertices.Clear();
                e.Use();
                RepaintHost();
                return;
            }
            if (hoverPolygon >= 0 && (hoverLayer != layerIndex || hoverPolygon != selectedPolygon))
                SelectHovered();
            if (ActivePolygon?.points == null || layer == null)
            {
                e.Use();
                return;
            }
            var kind = tool == TerrainTool.Move ? DragKind.Move
                : tool == TerrainTool.Scale ? DragKind.Scale : DragKind.Rotate;
            BeginDrag(id, kind, e);
            CaptureTarget(null);
            float distance = (mouseWorld - dragPivot).magnitude;
            dragStartDistance = Mathf.Max(distance, 24f / zoom);
            dragStartAngle = Mathf.Atan2(mouseWorld.y - dragPivot.y, mouseWorld.x - dragPivot.x);
            e.Use();
            RepaintHost();
        }

        private void SelectHovered()
        {
            if (hoverLayer != layerIndex)
            {
                layerIndex = hoverLayer;
                selectedVertices.Clear();
                RepaintHost();
            }
            SelectPolygon(hoverPolygon);
        }

        private void CaptureTarget(Vector2? anchor)
        {
            dragIndices.Clear();
            dragOrigins.Clear();
            var polygon = ActivePolygon;
            if (polygon?.points == null)
                return;
            if (!GetTarget(polygon, dragIndices))
                return;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < dragIndices.Count; i++)
            {
                var point = polygon.points[dragIndices[i]];
                dragOrigins.Add(point);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            dragPivot = (min + max) * 0.5f;
            dragAnchor = anchor ?? (dragOrigins.Count > 0 ? dragOrigins[0] : Vector2.zero);
        }

        private bool GetTarget(TerrainPolygon polygon, List<int> indices)
        {
            indices.Clear();
            if (polygon?.points == null || polygon.points.Count == 0)
                return false;
            foreach (int index in selectedVertices)
                if (index >= 0 && index < polygon.points.Count)
                    indices.Add(index);
            indices.Sort();
            if (indices.Count == 0)
                for (int i = 0; i < polygon.points.Count; i++)
                    indices.Add(i);
            return true;
        }

        private void EnsureUndo(string label)
        {
            if (dragUndo)
                return;
            Undo.RecordObject(def, label);
            dragUndo = true;
        }

        private void OnMouseDrag(Event e)
        {
            if (drag == DragKind.Pan)
            {
                pan += new Vector2(-e.delta.x, e.delta.y) / zoom;
                dragMoved = true;
                RepaintHost();
                return;
            }
            if (drag == DragKind.Freehand)
            {
                dragMoved = true;
                var lastScreen = ToScreen(viewRect, freehandPoints[freehandPoints.Count - 1]);
                if ((lastScreen - e.mousePosition).magnitude >= 3f)
                    freehandPoints.Add(mouseWorld);
                RepaintHost();
                return;
            }
            if (drag == DragKind.Shape)
            {
                dragMoved = true;
                RepaintHost();
                return;
            }
            if (!dragMoved && (e.mousePosition - dragStartScreen).magnitude < DragThreshold)
                return;
            dragMoved = true;
            var polygon = ActivePolygon;
            switch (drag)
            {
                case DragKind.Move:
                    if (polygon?.points == null)
                        break;
                    EnsureUndo("Move Terrain Points");
                    var raw = mouseWorld - dragStartWorld;
                    if (e.shift)
                    {
                        if (Mathf.Abs(raw.x) >= Mathf.Abs(raw.y))
                            raw.y = 0f;
                        else
                            raw.x = 0f;
                    }
                    var delta = Snap(dragAnchor + raw) - dragAnchor;
                    ApplyToTarget(polygon, origin => origin + delta);
                    transformLabel = $"Δ {delta.x:0.##}, {delta.y:0.##}";
                    CommitLive();
                    break;
                case DragKind.Scale:
                    if (polygon?.points == null)
                        break;
                    EnsureUndo("Scale Terrain Points");
                    float factor = (mouseWorld - dragPivot).magnitude / dragStartDistance;
                    factor = Mathf.Clamp(factor, 0.02f, 100f);
                    if (e.shift)
                        factor = Mathf.Max(0.1f, Mathf.Round(factor * 10f) / 10f);
                    var pivot = dragPivot;
                    ApplyToTarget(polygon, origin => pivot + (origin - pivot) * factor);
                    transformLabel = $"x{factor:0.##}";
                    CommitLive();
                    break;
                case DragKind.Rotate:
                    if (polygon?.points == null)
                        break;
                    EnsureUndo("Rotate Terrain Points");
                    float angle = Mathf.Atan2(mouseWorld.y - dragPivot.y, mouseWorld.x - dragPivot.x) -
                        dragStartAngle;
                    float degrees = Mathf.Repeat(angle * Mathf.Rad2Deg + 180f, 360f) - 180f;
                    if (e.shift)
                        degrees = Mathf.Round(degrees / 15f) * 15f;
                    var center = dragPivot;
                    ApplyToTarget(polygon, origin => center + Rotate(origin - center, degrees));
                    transformLabel = $"{degrees:0.#}°";
                    CommitLive();
                    break;
                case DragKind.Box:
                    boxEnd = e.mousePosition;
                    RepaintHost();
                    break;
            }
        }

        private void ApplyToTarget(TerrainPolygon polygon, System.Func<Vector2, Vector2> transform)
        {
            for (int i = 0; i < dragIndices.Count; i++)
            {
                int index = dragIndices[i];
                if (index >= 0 && index < polygon.points.Count)
                    polygon.points[index] = transform(dragOrigins[i]);
            }
        }

        private void OnMouseUp(Rect rect, Event e)
        {
            var kind = drag;
            bool moved = dragMoved;
            int button = dragButton;
            drag = DragKind.None;
            dragMoved = false;
            transformLabel = null;
            if (kind == DragKind.Pan)
            {
                if (!moved && button == 1 && tool == TerrainTool.Draw && drawPoints.Count > 0)
                    drawPoints.RemoveAt(drawPoints.Count - 1);
                RepaintHost();
                return;
            }
            if (kind == DragKind.Freehand)
            {
                FinishFreehand();
                RepaintHost();
                return;
            }
            if (kind == DragKind.Shape)
            {
                if (moved)
                    FinishShape();
                RepaintHost();
                return;
            }
            if (kind == DragKind.Box)
            {
                SelectInBox(rect, Rect.MinMaxRect(Mathf.Min(dragStartScreen.x, boxEnd.x),
                    Mathf.Min(dragStartScreen.y, boxEnd.y), Mathf.Max(dragStartScreen.x, boxEnd.x),
                    Mathf.Max(dragStartScreen.y, boxEnd.y)));
                RepaintHost();
                return;
            }
            if (kind != DragKind.None && moved && dragUndo)
                FinishEdit();
            RepaintHost();
        }

        private void SelectInBox(Rect rect, Rect box)
        {
            var polygon = ActivePolygon;
            if (polygon?.points == null)
                return;
            if (box.width < DragThreshold && box.height < DragThreshold)
                return;
            for (int i = 0; i < polygon.points.Count; i++)
                if (box.Contains(ToScreen(rect, polygon.points[i])))
                    selectedVertices.Add(i);
        }

        private void FinishEdit()
        {
            var layer = ActiveLayer;
            var polygon = ActivePolygon;
            if (layer == null)
                return;
            int before = polygon?.points?.Count ?? 0;
            layer.Sanitize();
            int after = ActivePolygon?.points?.Count ?? 0;
            if (before != after)
                selectedVertices.Clear();
            Commit();
        }

        private void OnKeyDown(Event e)
        {
            if (EditorGUIUtility.editingTextField)
                return;
            bool ctrl = ActionPressed;
            switch (e.keyCode)
            {
                case KeyCode.F:
                    if (e.shift)
                        Frame(def.ComputeBounds());
                    else
                        FrameSelection(def);
                    e.Use();
                    break;
                case KeyCode.Delete:
                case KeyCode.Backspace:
                    if (tool == TerrainTool.Draw && drawPoints.Count > 0)
                        drawPoints.RemoveAt(drawPoints.Count - 1);
                    else
                        DeleteSelection();
                    e.Use();
                    break;
                case KeyCode.Escape:
                    if (drawPoints.Count > 0)
                        drawPoints.Clear();
                    else if (selectedVertices.Count > 0)
                        selectedVertices.Clear();
                    else
                        SetTool(TerrainTool.Edit);
                    e.Use();
                    break;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    FinishDrawing();
                    e.Use();
                    break;
                case KeyCode.A:
                    if (ctrl)
                    {
                        SelectAllVertices();
                        e.Use();
                    }
                    break;
                case KeyCode.D:
                    if (ctrl)
                        DuplicatePolygon();
                    else
                        break;
                    e.Use();
                    break;
                case KeyCode.V:
                    if (!ctrl)
                    {
                        SetTool(TerrainTool.Edit);
                        e.Use();
                    }
                    break;
                case KeyCode.P:
                    if (!ctrl)
                    {
                        SetTool(TerrainTool.Draw);
                        e.Use();
                    }
                    break;
                case KeyCode.B:
                    if (!ctrl)
                    {
                        SetTool(TerrainTool.Freehand);
                        e.Use();
                    }
                    break;
                case KeyCode.U:
                    if (!ctrl)
                    {
                        SetTool(TerrainTool.Rectangle);
                        e.Use();
                    }
                    break;
                case KeyCode.O:
                    if (!ctrl)
                    {
                        SetTool(TerrainTool.Ellipse);
                        e.Use();
                    }
                    break;
                case KeyCode.G:
                    if (!ctrl)
                    {
                        SetTool(TerrainTool.Move);
                        e.Use();
                    }
                    break;
                case KeyCode.S:
                    if (!ctrl)
                    {
                        SetTool(TerrainTool.Scale);
                        e.Use();
                    }
                    break;
                case KeyCode.R:
                    if (!ctrl)
                    {
                        SetTool(TerrainTool.Rotate);
                        e.Use();
                    }
                    break;
                case KeyCode.LeftArrow:
                    Nudge(new Vector2(-1f, 0f), e.shift);
                    e.Use();
                    break;
                case KeyCode.RightArrow:
                    Nudge(new Vector2(1f, 0f), e.shift);
                    e.Use();
                    break;
                case KeyCode.UpArrow:
                    Nudge(new Vector2(0f, 1f), e.shift);
                    e.Use();
                    break;
                case KeyCode.DownArrow:
                    Nudge(new Vector2(0f, -1f), e.shift);
                    e.Use();
                    break;
            }
            RepaintHost();
        }

        private void Nudge(Vector2 direction, bool large)
        {
            var polygon = ActivePolygon;
            if (polygon?.points == null)
                return;
            float step = snap && snapSize > 0f ? snapSize : 0.1f;
            var delta = direction * step * (large ? 5f : 1f);
            ModifyTarget("Nudge Terrain Points", p => p + delta, false);
        }

        private void ModifyTarget(string label, System.Func<Vector2, Vector2> transform, bool reverse)
        {
            var polygon = ActivePolygon;
            if (!GetTarget(polygon, targetBuffer))
                return;
            Undo.RecordObject(def, label);
            for (int i = 0; i < targetBuffer.Count; i++)
                polygon.points[targetBuffer[i]] = transform(polygon.points[targetBuffer[i]]);
            if (reverse && selectedVertices.Count == 0)
                polygon.points.Reverse();
            FinishEdit();
        }

        private Vector2 TargetCenter()
        {
            var polygon = ActivePolygon;
            if (!GetTarget(polygon, targetBuffer))
                return Vector2.zero;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < targetBuffer.Count; i++)
            {
                var point = polygon.points[targetBuffer[i]];
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            return (min + max) * 0.5f;
        }

        public void Flip(bool horizontal)
        {
            var center = TargetCenter();
            ModifyTarget("Flip Terrain Polygon", p => horizontal
                ? new Vector2(2f * center.x - p.x, p.y)
                : new Vector2(p.x, 2f * center.y - p.y), true);
            RepaintHost();
        }

        public void RotateQuarter(bool clockwise)
        {
            var center = TargetCenter();
            float degrees = clockwise ? -90f : 90f;
            ModifyTarget("Rotate Terrain Polygon", p => center + Rotate(p - center, degrees), false);
            RepaintHost();
        }

        public void SnapToGrid()
        {
            float step = snapSize > 0f ? snapSize : 0.5f;
            ModifyTarget("Snap Terrain Points", p => new Vector2(Mathf.Round(p.x / step) * step,
                Mathf.Round(p.y / step) * step), false);
            RepaintHost();
        }

        public void SelectAllVertices()
        {
            var polygon = ActivePolygon;
            if (polygon?.points == null)
                return;
            selectedVertices.Clear();
            for (int i = 0; i < polygon.points.Count; i++)
                selectedVertices.Add(i);
            RepaintHost();
        }

        public void DeleteSelection()
        {
            var polygon = ActivePolygon;
            if (polygon?.points == null)
                return;
            if (selectedVertices.Count == 0)
            {
                DeletePolygon();
                return;
            }
            if (polygon.points.Count - selectedVertices.Count < 3)
                return;
            Undo.RecordObject(def, "Remove Terrain Vertices");
            var order = new List<int>(selectedVertices);
            order.Sort();
            for (int i = order.Count - 1; i >= 0; i--)
                if (order[i] >= 0 && order[i] < polygon.points.Count)
                    polygon.points.RemoveAt(order[i]);
            selectedVertices.Clear();
            Commit();
        }

        public void AddRectangle()
        {
            var layer = ActiveLayer;
            if (layer == null)
                return;
            layer.EnsurePolygons();
            Undo.RecordObject(def, "Add Terrain Polygon");
            float half = Mathf.Clamp(viewSize.x / zoom * 0.12f, 0.5f, 30f);
            if (snap && snapSize > 0f)
                half = Mathf.Max(snapSize, Mathf.Round(half / snapSize) * snapSize);
            var center = Snap(pan);
            layer.AddPolygon(new[]
            {
                center + new Vector2(-half, -half), center + new Vector2(half, -half),
                center + new Vector2(half, half), center + new Vector2(-half, half)
            });
            selectedPolygon = layer.polygons.Count - 1;
            selectedVertices.Clear();
            Commit();
        }

        public void DuplicatePolygon()
        {
            var layer = ActiveLayer;
            var polygon = ActivePolygon;
            if (layer == null || polygon == null)
                return;
            Undo.RecordObject(def, "Duplicate Terrain Polygon");
            var copy = polygon.Clone();
            float step = snap && snapSize > 0f ? Mathf.Max(snapSize, 0.5f) : 1f;
            for (int i = 0; i < copy.points.Count; i++)
                copy.points[i] += new Vector2(step, -step);
            layer.polygons.Add(copy);
            selectedPolygon = layer.polygons.Count - 1;
            selectedVertices.Clear();
            Commit();
        }

        public void DeletePolygon()
        {
            var layer = ActiveLayer;
            if (layer?.polygons == null || layer.polygons.Count == 0)
                return;
            Undo.RecordObject(def, "Remove Terrain Polygon");
            int index = Mathf.Clamp(selectedPolygon, 0, layer.polygons.Count - 1);
            layer.polygons.RemoveAt(index);
            selectedPolygon = Mathf.Clamp(index, 0, Mathf.Max(0, layer.polygons.Count - 1));
            selectedVertices.Clear();
            Commit();
        }

        public void CyclePolygon(int delta)
        {
            var layer = ActiveLayer;
            if (layer?.polygons == null || layer.polygons.Count == 0)
                return;
            int count = layer.polygons.Count;
            SelectPolygon((selectedPolygon + delta + count) % count);
            RepaintHost();
        }

        private void FinishDrawing()
        {
            if (drawPoints.Count < 3)
                return;
            var layer = ActiveLayer;
            if (layer == null)
                return;
            layer.EnsurePolygons();
            Undo.RecordObject(def, "Add Terrain Polygon");
            var polygon = layer.AddPolygon(drawPoints);
            PolygonUtility.Sanitize(polygon.points, 0.0005f);
            if (polygon.points.Count < 3)
                layer.polygons.Remove(polygon);
            else
                selectedPolygon = layer.polygons.Count - 1;
            selectedVertices.Clear();
            drawPoints.Clear();
            Commit();
        }

        private void GetShapeBounds(out Vector2 min, out Vector2 max)
        {
            var a = Snap(dragStartWorld);
            var b = Snap(mouseWorld);
            var d = b - a;
            if (Event.current.shift)
            {
                float side = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y));
                d = new Vector2(Mathf.Sign(d.x) * side, Mathf.Sign(d.y) * side);
            }
            if (ActionPressed)
            {
                var extent = new Vector2(Mathf.Abs(d.x), Mathf.Abs(d.y));
                min = a - extent;
                max = a + extent;
                return;
            }
            var p = a + d;
            min = Vector2.Min(a, p);
            max = Vector2.Max(a, p);
        }

        private void BuildShape(Vector2 min, Vector2 max, List<Vector2> result)
        {
            result.Clear();
            if (tool == TerrainTool.Rectangle)
            {
                result.Add(new Vector2(min.x, min.y));
                result.Add(new Vector2(max.x, min.y));
                result.Add(new Vector2(max.x, max.y));
                result.Add(new Vector2(min.x, max.y));
                return;
            }
            var center = (min + max) * 0.5f;
            var radius = (max - min) * 0.5f;
            int segments = Mathf.Clamp(ellipseSegments, 6, 128);
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                result.Add(center + new Vector2(Mathf.Cos(angle) * radius.x, Mathf.Sin(angle) * radius.y));
            }
        }

        private void FinishShape()
        {
            GetShapeBounds(out var min, out var max);
            if (max.x - min.x < 0.01f || max.y - min.y < 0.01f)
                return;
            BuildShape(min, max, shapeBuffer);
            AddPolygonFrom(shapeBuffer, "Add Terrain Shape");
        }

        private void FinishFreehand()
        {
            if (freehandPoints.Count >= 3)
            {
                var result = SimplifyClosed(freehandPoints, Mathf.Max(0.5f, freehandDetail) / zoom);
                if (snap && snapSize > 0f)
                    for (int i = 0; i < result.Count; i++)
                        result[i] = Snap(result[i]);
                AddPolygonFrom(result, "Add Freehand Terrain Polygon");
            }
            freehandPoints.Clear();
        }

        private void AddPolygonFrom(List<Vector2> points, string label)
        {
            var layer = ActiveLayer;
            if (layer == null || points.Count < 3)
                return;
            layer.EnsurePolygons();
            Undo.RecordObject(def, label);
            var polygon = layer.AddPolygon(points);
            PolygonUtility.Sanitize(polygon.points, 0.0005f);
            if (polygon.points.Count < 3 || Mathf.Abs(PolygonUtility.SignedAreaXZ(polygon.points)) < 1e-4f)
                layer.polygons.Remove(polygon);
            else
                selectedPolygon = layer.polygons.Count - 1;
            selectedVertices.Clear();
            Commit();
        }

        private static List<Vector2> SimplifyClosed(List<Vector2> source, float tolerance)
        {
            var points = new List<Vector2>(source);
            while (points.Count > 3 && (points[0] - points[points.Count - 1]).sqrMagnitude < tolerance * tolerance)
                points.RemoveAt(points.Count - 1);
            if (points.Count <= 3)
                return points;
            int far = 0;
            float best = -1f;
            for (int i = 1; i < points.Count; i++)
            {
                float distance = (points[i] - points[0]).sqrMagnitude;
                if (distance > best)
                {
                    best = distance;
                    far = i;
                }
            }
            var first = new List<Vector2>();
            for (int i = 0; i <= far; i++)
                first.Add(points[i]);
            var second = new List<Vector2>();
            for (int i = far; i < points.Count; i++)
                second.Add(points[i]);
            second.Add(points[0]);
            var result = new List<Vector2>();
            SimplifyOpen(first, tolerance, result);
            var tail = new List<Vector2>();
            SimplifyOpen(second, tolerance, tail);
            for (int i = 1; i < tail.Count - 1; i++)
                result.Add(tail[i]);
            if (result.Count > 1 && (result[0] - result[result.Count - 1]).sqrMagnitude < 1e-8f)
                result.RemoveAt(result.Count - 1);
            return result;
        }

        private static void SimplifyOpen(List<Vector2> chain, float tolerance, List<Vector2> result)
        {
            var keep = new bool[chain.Count];
            keep[0] = true;
            keep[chain.Count - 1] = true;
            var stack = new Stack<Vector2Int>();
            stack.Push(new Vector2Int(0, chain.Count - 1));
            while (stack.Count > 0)
            {
                var range = stack.Pop();
                float worst = tolerance;
                int index = -1;
                for (int i = range.x + 1; i < range.y; i++)
                {
                    float distance = (ClosestOnSegment(chain[range.x], chain[range.y], chain[i]) - chain[i]).magnitude;
                    if (distance > worst)
                    {
                        worst = distance;
                        index = i;
                    }
                }
                if (index < 0)
                    continue;
                keep[index] = true;
                stack.Push(new Vector2Int(range.x, index));
                stack.Push(new Vector2Int(index, range.y));
            }
            for (int i = 0; i < chain.Count; i++)
                if (keep[i])
                    result.Add(chain[i]);
        }

        public void Simplify()
        {
            var polygon = ActivePolygon;
            if (polygon?.points == null || polygon.points.Count <= 3)
                return;
            float tolerance = Mathf.Max(0.05f, snap && snapSize > 0f ? snapSize * 0.35f : 0.1f);
            var result = SimplifyClosed(polygon.points, tolerance);
            if (result.Count < 3 || result.Count == polygon.points.Count)
                return;
            Undo.RecordObject(def, "Simplify Terrain Polygon");
            polygon.points.Clear();
            polygon.points.AddRange(result);
            selectedVertices.Clear();
            FinishEdit();
        }

        public void Smooth()
        {
            var polygon = ActivePolygon;
            if (polygon?.points == null || polygon.points.Count < 3 || polygon.points.Count > 300)
                return;
            Undo.RecordObject(def, "Smooth Terrain Polygon");
            var source = new List<Vector2>(polygon.points);
            polygon.points.Clear();
            for (int i = 0; i < source.Count; i++)
            {
                var a = source[i];
                var b = source[(i + 1) % source.Count];
                polygon.points.Add(Vector2.Lerp(a, b, 0.25f));
                polygon.points.Add(Vector2.Lerp(a, b, 0.75f));
            }
            selectedVertices.Clear();
            FinishEdit();
        }

        public void Offset(float distance)
        {
            var polygon = ActivePolygon;
            if (polygon?.points == null || polygon.points.Count < 3 || Mathf.Abs(distance) < 1e-4f)
                return;
            Undo.RecordObject(def, "Offset Terrain Polygon");
            PolygonUtility.Inset(polygon.points, -distance);
            FinishEdit();
        }

        private void RepaintHost()
        {
            if (host)
                host.Repaint();
        }

        private void CommitLive()
        {
            if (def)
                EditorUtility.SetDirty(def);
            liveChanged?.Invoke();
            RepaintHost();
        }

        private void Commit()
        {
            if (def)
                EditorUtility.SetDirty(def);
            changed?.Invoke();
            RepaintHost();
        }

        private Vector2 Snap(Vector2 value)
        {
            if (!snap || snapSize <= 0f)
                return value;
            return new Vector2(Mathf.Round(value.x / snapSize) * snapSize,
                Mathf.Round(value.y / snapSize) * snapSize);
        }

        private static Vector2 Rotate(Vector2 value, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(value.x * cos - value.y * sin, value.x * sin + value.y * cos);
        }

        public Vector2 WorldAt(Rect rect, Vector2 screen)
        {
            return new Vector2(pan.x + (screen.x - rect.center.x) / zoom,
                pan.y - (screen.y - rect.center.y) / zoom);
        }

        public Vector2 ToScreen(Rect rect, Vector2 world)
        {
            return new Vector2(rect.center.x + (world.x - pan.x) * zoom,
                rect.center.y - (world.y - pan.y) * zoom);
        }

        private void EnsureStyles()
        {
            if (chipStyle != null)
                return;
            chipStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.92f, 0.92f, 0.92f) }
            };
        }

        private void Paint(Rect rect)
        {
            EnsureStyles();
            var mouseLocal = Event.current.mousePosition - rect.position;
            canvasOrigin = rect.position;
            var local = new Rect(0f, 0f, rect.width, rect.height);
            EditorGUIUtility.AddCursorRect(rect, CursorFor());
            GUI.BeginClip(rect);
            EditorGUI.DrawRect(local, Background);
            if (showGrid)
                DrawGrid(local);
            PaintLayers(local);
            PaintActive(local, mouseLocal);
            PaintTool(local, mouseLocal);
            PaintOverlay(local, mouseLocal);
            GUI.EndClip();
        }

        private MouseCursor CursorFor()
        {
            if (drag == DragKind.Pan)
                return MouseCursor.Pan;
            switch (tool)
            {
                case TerrainTool.Draw:
                case TerrainTool.Freehand:
                case TerrainTool.Rectangle:
                case TerrainTool.Ellipse:
                    return MouseCursor.ArrowPlus;
                case TerrainTool.Move:
                    return MouseCursor.MoveArrow;
                case TerrainTool.Scale:
                    return MouseCursor.ScaleArrow;
                case TerrainTool.Rotate:
                    return MouseCursor.RotateArrow;
            }
            if (hotVertex >= 0)
                return ActionPressed ? MouseCursor.ArrowMinus : MouseCursor.MoveArrow;
            if (hotEdge >= 0)
                return MouseCursor.ArrowPlus;
            if (hoverPolygon >= 0)
                return MouseCursor.MoveArrow;
            return MouseCursor.Arrow;
        }

        private void DrawGrid(Rect view)
        {
            float major = Mathf.Max(0.01f, gridSize);
            while (major * zoom < 28f)
                major *= 5f;
            float minor = major / 5f;
            if (minor * zoom >= 9f)
                DrawGridLines(view, minor, new Color(1f, 1f, 1f, 0.035f));
            DrawGridLines(view, major, new Color(1f, 1f, 1f, 0.085f));
            var axisX = new Color(0.9f, 0.3f, 0.3f, 0.55f);
            var axisY = new Color(0.35f, 0.55f, 1f, 0.55f);
            float ax = view.center.x + (0f - pan.x) * zoom;
            float ay = view.center.y - (0f - pan.y) * zoom;
            if (ax >= 0f && ax <= view.width)
                EditorGUI.DrawRect(new Rect(ax - 0.5f, 0f, 1.5f, view.height), axisY);
            if (ay >= 0f && ay <= view.height)
                EditorGUI.DrawRect(new Rect(0f, ay - 0.5f, view.width, 1.5f), axisX);
        }

        private void DrawGridLines(Rect view, float step, Color color)
        {
            float minX = pan.x - view.width * 0.5f / zoom;
            float maxX = pan.x + view.width * 0.5f / zoom;
            float minY = pan.y - view.height * 0.5f / zoom;
            float maxY = pan.y + view.height * 0.5f / zoom;
            int fromX = Mathf.FloorToInt(minX / step);
            int toX = Mathf.CeilToInt(maxX / step);
            for (int i = fromX; i <= toX; i++)
            {
                float x = view.center.x + (i * step - pan.x) * zoom;
                EditorGUI.DrawRect(new Rect(x, 0f, 1f, view.height), color);
            }
            int fromY = Mathf.FloorToInt(minY / step);
            int toY = Mathf.CeilToInt(maxY / step);
            for (int i = fromY; i <= toY; i++)
            {
                float y = view.center.y - (i * step - pan.y) * zoom;
                EditorGUI.DrawRect(new Rect(0f, y, view.width, 1f), color);
            }
        }

        private void PaintLayers(Rect view)
        {
            orderBuffer.Clear();
            for (int i = 0; i < def.Count; i++)
                if (def[i] != null)
                    orderBuffer.Add(i);
            orderBuffer.Sort((a, b) => def[a].height.CompareTo(def[b].height));
            for (int k = 0; k < orderBuffer.Count; k++)
                PaintLayer(view, orderBuffer[k], def[orderBuffer[k]]);
        }

        private void PaintLayer(Rect view, int index, TerrainLayer layer)
        {
            bool active = index == layerIndex;
            if (!active && !showOtherLayers)
                return;
            layer.EnsurePolygons();
            float fillAlpha = !layer.visible ? 0.05f : active ? 0.34f : 0.14f;
            for (int n = 0; n < layer.polygons.Count; n++)
            {
                var polygon = layer.polygons[n];
                if (polygon?.points == null || polygon.points.Count < 2)
                    continue;
                bool activePolygon = active && n == selectedPolygon;
                bool hovered = hoverLayer == index && hoverPolygon == n && !activePolygon;
                var screen = new Vector3[polygon.points.Count];
                for (int p = 0; p < screen.Length; p++)
                    screen[p] = ToScreen(view, polygon.points[p]);
                if (showFill && screen.Length >= 3)
                    FillPolygon(polygon.points, screen,
                        new Color(layer.color.r, layer.color.g, layer.color.b, hovered ? fillAlpha + 0.1f : fillAlpha));
                Color outline;
                float width;
                if (activePolygon)
                {
                    outline = SelectedOutline;
                    width = 2.6f;
                }
                else if (active)
                {
                    outline = Color.Lerp(layer.color, Color.white, 0.35f);
                    width = hovered ? 2.4f : 1.8f;
                }
                else
                {
                    outline = Color.Lerp(layer.color, new Color(0.55f, 0.55f, 0.55f), 0.45f);
                    outline.a = layer.visible ? 0.75f : 0.35f;
                    width = hovered ? 2f : 1.2f;
                }
                Handles.color = outline;
                var closed = new Vector3[screen.Length + 1];
                System.Array.Copy(screen, closed, screen.Length);
                closed[screen.Length] = screen[0];
                Handles.DrawAAPolyLine(width, closed);
                if (active && !activePolygon)
                    for (int p = 0; p < screen.Length; p++)
                        EditorGUI.DrawRect(new Rect(screen[p].x - 2f, screen[p].y - 2f, 4f, 4f), outline);
            }
        }

        private void FillPolygon(List<Vector2> points, Vector3[] screen, Color color)
        {
            Handles.color = color;
            if (IsConvex(points))
            {
                Handles.DrawAAConvexPolygon(screen);
                return;
            }
            if (!PolygonUtility.Triangulate(points, triangleBuffer))
                return;
            for (int t = 0; t + 2 < triangleBuffer.Count; t += 3)
                Handles.DrawAAConvexPolygon(screen[triangleBuffer[t]], screen[triangleBuffer[t + 1]],
                    screen[triangleBuffer[t + 2]]);
        }

        private static bool IsConvex(List<Vector2> points)
        {
            if (points.Count < 4)
                return true;
            float sign = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                float cross = PolygonUtility.Cross(points[i], points[(i + 1) % points.Count],
                    points[(i + 2) % points.Count]);
                if (Mathf.Abs(cross) < 1e-7f)
                    continue;
                if (sign == 0f)
                    sign = Mathf.Sign(cross);
                else if (Mathf.Sign(cross) != sign)
                    return false;
            }
            return true;
        }

        private void PaintActive(Rect view, Vector2 mouse)
        {
            var polygon = ActivePolygon;
            if (polygon?.points == null || polygon.points.Count == 0)
                return;
            int count = polygon.points.Count;
            if (showLengths && count >= 2)
            {
                for (int i = 0; i < count; i++)
                {
                    var a = polygon.points[i];
                    var b = polygon.points[(i + 1) % count];
                    var sa = ToScreen(view, a);
                    var sb = ToScreen(view, b);
                    if ((sa - sb).magnitude < 54f)
                        continue;
                    DrawChip((sa + sb) * 0.5f, (b - a).magnitude.ToString("0.##"));
                }
            }
            bool remove = ActionPressed && tool == TerrainTool.Edit;
            for (int i = 0; i < count; i++)
            {
                var screen = ToScreen(view, polygon.points[i]);
                bool selected = selectedVertices.Contains(i);
                bool hot = i == hotVertex;
                var color = remove && hot ? RemoveColor : selected ? HandleSelected : HandleColor;
                DrawHandle(screen, color, hot);
            }
            if (hotEdge >= 0 && hotVertex < 0 && ActionPressed)
                DrawInsertMarker(ToScreen(view, insertPoint));
        }

        private void PaintTool(Rect view, Vector2 mouse)
        {
            if (tool == TerrainTool.Draw)
            {
                if (drawPoints.Count > 0)
                {
                    Handles.color = DrawColor;
                    for (int i = 0; i + 1 < drawPoints.Count; i++)
                        Handles.DrawAAPolyLine(2f, ToScreen(view, drawPoints[i]), ToScreen(view, drawPoints[i + 1]));
                    var last = ToScreen(view, drawPoints[drawPoints.Count - 1]);
                    var preview = mouseInside ? ToScreen(view, Snap(mouseWorld)) : last;
                    Handles.color = new Color(DrawColor.r, DrawColor.g, DrawColor.b, 0.55f);
                    Handles.DrawDottedLine(last, preview, 4f);
                    if (drawPoints.Count >= 3)
                    {
                        var first = ToScreen(view, drawPoints[0]);
                        Handles.DrawDottedLine(preview, first, 4f);
                        if ((first - mouse).magnitude <= CloseRadius)
                        {
                            Handles.color = SelectedOutline;
                            Handles.DrawWireDisc(first, Vector3.forward, CloseRadius * 0.8f);
                        }
                    }
                    for (int i = 0; i < drawPoints.Count; i++)
                        DrawHandle(ToScreen(view, drawPoints[i]), DrawColor, false);
                }
                if (mouseInside)
                    DrawHandle(ToScreen(view, Snap(mouseWorld)), new Color(DrawColor.r, DrawColor.g, DrawColor.b, 0.7f),
                        false);
                return;
            }
            if (tool == TerrainTool.Freehand)
            {
                if (freehandPoints.Count > 1)
                {
                    var line = new Vector3[freehandPoints.Count + 1];
                    for (int i = 0; i < freehandPoints.Count; i++)
                        line[i] = ToScreen(view, freehandPoints[i]);
                    line[freehandPoints.Count] = line[0];
                    Handles.color = DrawColor;
                    Handles.DrawAAPolyLine(2.2f, line);
                    if (freehandPoints.Count >= 3)
                    {
                        var preview = SimplifyClosed(freehandPoints, Mathf.Max(0.5f, freehandDetail) / zoom);
                        Handles.color = SelectedOutline;
                        for (int i = 0; i < preview.Count; i++)
                        {
                            var s = ToScreen(view, preview[i]);
                            EditorGUI.DrawRect(new Rect(s.x - 2.5f, s.y - 2.5f, 5f, 5f), SelectedOutline);
                        }
                    }
                }
                else if (mouseInside)
                    DrawHandle(mouse, new Color(DrawColor.r, DrawColor.g, DrawColor.b, 0.7f), false);
                return;
            }
            if (tool == TerrainTool.Rectangle || tool == TerrainTool.Ellipse)
            {
                if (drag == DragKind.Shape)
                {
                    GetShapeBounds(out var min, out var max);
                    BuildShape(min, max, shapeBuffer);
                    var line = new Vector3[shapeBuffer.Count + 1];
                    for (int i = 0; i < shapeBuffer.Count; i++)
                        line[i] = ToScreen(view, shapeBuffer[i]);
                    line[shapeBuffer.Count] = line[0];
                    Handles.color = DrawColor;
                    Handles.DrawAAPolyLine(2.2f, line);
                    DrawChip(mouse + new Vector2(18f, -16f), $"{max.x - min.x:0.##} × {max.y - min.y:0.##}");
                }
                else if (mouseInside)
                    DrawHandle(ToScreen(view, Snap(mouseWorld)), new Color(DrawColor.r, DrawColor.g, DrawColor.b, 0.7f),
                        false);
                return;
            }
            if (tool == TerrainTool.Edit)
            {
                if (drag == DragKind.Box)
                {
                    var a = dragStartScreen - canvasOrigin;
                    var b = boxEnd - canvasOrigin;
                    var box = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x),
                        Mathf.Max(a.y, b.y));
                    EditorGUI.DrawRect(box, new Color(0.35f, 0.6f, 1f, 0.15f));
                    Handles.color = new Color(0.45f, 0.7f, 1f, 0.9f);
                    Handles.DrawSolidRectangleWithOutline(box, Color.clear, Handles.color);
                }
                if (drag == DragKind.Move && transformLabel != null)
                    DrawChip(mouse + new Vector2(18f, -16f), transformLabel);
                return;
            }
            var polygon = ActivePolygon;
            if (polygon?.points == null)
                return;
            Vector2 pivot = drag == DragKind.None ? TargetCenter() : dragPivot;
            var center = ToScreen(view, pivot);
            Handles.color = new Color(1f, 0.85f, 0.3f, 0.9f);
            Handles.DrawLine(center + new Vector2(-8f, 0f), center + new Vector2(8f, 0f));
            Handles.DrawLine(center + new Vector2(0f, -8f), center + new Vector2(0f, 8f));
            if (tool == TerrainTool.Rotate)
                Handles.DrawWireDisc(center, Vector3.forward, 34f);
            if (drag == DragKind.Scale || drag == DragKind.Rotate)
            {
                Handles.color = new Color(1f, 0.85f, 0.3f, 0.5f);
                Handles.DrawDottedLine(center, mouse, 4f);
            }
            if (transformLabel != null)
                DrawChip(mouse + new Vector2(18f, -16f), transformLabel);
        }

        private void PaintOverlay(Rect view, Vector2 mouse)
        {
            var layer = ActiveLayer;
            if (layer != null)
            {
                layer.EnsurePolygons();
                var polygon = ActivePolygon;
                string text = $"{layerIndex}. {layer.name}  ·  폴리곤 " +
                    $"{(layer.polygons.Count == 0 ? 0 : selectedPolygon + 1)}/{layer.polygons.Count}";
                if (polygon?.points != null && polygon.points.Count > 0)
                {
                    var bounds = PolygonUtility.Bounds(polygon.points);
                    text += $"  ·  점 {polygon.points.Count}";
                    if (selectedVertices.Count > 0)
                        text += $" (선택 {selectedVertices.Count})";
                    text += $"  ·  {bounds.width:0.##} × {bounds.height:0.##}";
                }
                DrawChip(new Vector2(10f, 14f), text, true);
            }
            float major = Mathf.Max(0.01f, gridSize);
            while (major * zoom < 28f)
                major *= 5f;
            DrawChip(new Vector2(10f, view.height - 14f), $"격자 {major:0.##}m · 줌 {zoom:0.#}px/m", true);
            if (mouseInside)
                DrawChip(new Vector2(view.width - 10f, view.height - 14f), StatusText, false, true);
        }

        private void DrawChip(Vector2 position, string text, bool leftAligned = false, bool rightAligned = false)
        {
            var content = new GUIContent(text);
            var size = chipStyle.CalcSize(content) + new Vector2(8f, 2f);
            var rect = new Rect(position.x - size.x * 0.5f, position.y - size.y * 0.5f, size.x, size.y);
            if (leftAligned)
                rect.x = position.x;
            if (rightAligned)
                rect.x = position.x - size.x;
            EditorGUI.DrawRect(rect, new Color(0f, 0f, 0f, 0.55f));
            GUI.Label(rect, content, chipStyle);
        }

        private static void DrawHandle(Vector2 center, Color color, bool hovered)
        {
            float size = hovered ? HandleSize + 3f : HandleSize;
            var rect = new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size);
            EditorGUI.DrawRect(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f),
                new Color(0.05f, 0.05f, 0.05f, 0.9f));
            EditorGUI.DrawRect(rect, color);
        }

        private static void DrawInsertMarker(Vector2 center)
        {
            var rect = new Rect(center.x - HandleSize * 0.5f, center.y - HandleSize * 0.5f, HandleSize, HandleSize);
            EditorGUI.DrawRect(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f),
                new Color(0.05f, 0.05f, 0.05f, 0.9f));
            EditorGUI.DrawRect(rect, new Color(0.12f, 0.2f, 0.3f, 0.95f));
            EditorGUI.DrawRect(new Rect(center.x - 0.5f, center.y - 3.5f, 1f, 7f), InsertColor);
            EditorGUI.DrawRect(new Rect(center.x - 3.5f, center.y - 0.5f, 7f, 1f), InsertColor);
        }

        private static Vector2 ClosestOnSegment(Vector2 a, Vector2 b, Vector2 point)
        {
            var segment = b - a;
            float length = segment.sqrMagnitude;
            if (length <= 1e-6f)
                return a;
            float t = Mathf.Clamp01(Vector2.Dot(point - a, segment) / length);
            return a + segment * t;
        }

        private static GUIStyle Centered()
        {
            return new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.gray }
            };
        }
    }
}
