using System;
using System.IO;
using GrannyRacer.Racing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GrannyRacer.Editor
{
    public sealed class CircuitBuilderWindow : EditorWindow
    {
        private enum Template { SuburbSquare, MapleGardens, SchoolRun }
        private static readonly string[] Tabs = { "Route", "Scenery", "Race & lots" };
        private static readonly string[] SettingsFields = { "circuitName", "laps", "seed", "lotSpacing",
            "houseSetback", "arcadeFeatures", "neighborhoodDetails", "drivewayShortcut",
            "shortcutStartControl", "shortcutEndControl", "shortcutWidth" };
        [SerializeField] private CircuitRecipe recipe;
        [SerializeField] private bool editRoute = true;
        [SerializeField] private bool placeAssets;
        [SerializeField] private GameObject brush;
        [SerializeField] private float brushYaw;
        [SerializeField] private float brushScale = 1;
        [SerializeField] private float gridSize = 1;
        [SerializeField] private int selectedPoint;
        [SerializeField] private int tab;
        [SerializeField] private Template template;
        private Vector2 scroll;
        private string status = "Choose a template or select a saved recipe to start.";
        private string previewStatus = "Waiting for route preview.";
        private bool error, previewDirty = true, previewValid;
        private int dirtyCount = -1;
        private TrackWaypoint[] baked;
        private Vector3[] leftEdge, rightEdge, centerLine;
        private Bounds brushBounds;
        private bool brushValid;
        private double previewAfter;

        [MenuItem("Granny Racer/Circuit Builder/Open Builder")]
        public static void ShowWindow() => Open(Selection.activeObject as CircuitRecipe);

        public static void Open(CircuitRecipe selected)
        {
            if (Application.isBatchMode) return;
            var window = GetWindow<CircuitBuilderWindow>("Circuit Builder");
            if (selected != null) window.SelectRecipe(selected);
            window.minSize = new Vector2(390, 550);
            window.Show();
        }

        private void OnEnable()
        {
            SceneView.duringSceneGui += SceneGui;
            Undo.undoRedoPerformed += InvalidatePreview;
            InvalidatePreview();
            RefreshBrush();
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= SceneGui;
            Undo.undoRedoPerformed -= InvalidatePreview;
        }

        private void OnSelectionChange()
        {
            if (Selection.activeObject is CircuitRecipe selected && selected != recipe) SelectRecipe(selected);
        }

        private void SelectRecipe(CircuitRecipe selected)
        {
            recipe = selected;
            selectedPoint = 0;
            error = false;
            status = "Recipe selected. Edit, validate, then build to try it.";
            InvalidatePreview();
        }

        private void InvalidatePreview()
        {
            previewDirty = true;
            previewValid = false;
            baked = null;
            previewStatus = "Route changed. Updating preview…";
            previewAfter = EditorApplication.timeSinceStartup + .2;
            Repaint();
            SceneView.RepaintAll();
        }

        private void OnInspectorUpdate()
        {
            if (recipe == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            var current = EditorUtility.GetDirtyCount(recipe);
            if (dirtyCount != current) { dirtyCount = current; InvalidatePreview(); }
            if (!previewDirty || GUIUtility.hotControl != 0 || EditorApplication.timeSinceStartup < previewAfter) return;
            previewDirty = false;
            try
            {
                baked = CircuitLayout.Bake(recipe);
                GreyboxTrackGenerator.BuildRoadGeometry(baked, out var vertices, out _);
                leftEdge = new Vector3[baked.Length + 1];
                rightEdge = new Vector3[baked.Length + 1];
                centerLine = new Vector3[baked.Length + 1];
                for (var i = 0; i < baked.Length; i++)
                {
                    leftEdge[i] = vertices[i * 2] + Vector3.up * .2f;
                    rightEdge[i] = vertices[i * 2 + 1] + Vector3.up * .2f;
                    centerLine[i] = baked[i].position + Vector3.up * .2f;
                }
                leftEdge[baked.Length] = leftEdge[0];
                rightEdge[baked.Length] = rightEdge[0];
                centerLine[baked.Length] = centerLine[0];
                previewValid = true;
                previewStatus = $"{TrackLayoutBuilder.MeasureLapLength(baked):0} m lap · " +
                    $"{CircuitRouteEditing.CountCheckpoints(baked)} gates · {baked.Length} road samples\n" +
                    "Road preview valid. Validate also checks scenery.";
            }
            catch (ArgumentException exception) { baked = null; previewStatus = exception.Message; }
            Repaint();
            SceneView.RepaintAll();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("CIRCUIT MAKER", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                var selected = (CircuitRecipe)EditorGUILayout.ObjectField("Recipe", recipe, typeof(CircuitRecipe), false);
                if (selected != recipe) SelectRecipe(selected);
                using (new EditorGUILayout.HorizontalScope())
                {
                    template = (Template)EditorGUILayout.EnumPopup(template);
                    if (GUILayout.Button("New from template…")) Run(() => CreateRecipe(false));
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Open Suburb Square")) Run(CircuitSceneBuilder.CreateDefault);
                    using (new EditorGUI.DisabledScope(recipe == null))
                        if (GUILayout.Button("Duplicate recipe…")) Run(() => CreateRecipe(true));
                }
                if (recipe == null) return;
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Frame route")) FrameRoute();
                    if (GUILayout.Button("Save recipe")) Run(() => { AssetDatabase.SaveAssetIfDirty(recipe); status = "Recipe saved."; });
                    if (GUILayout.Button("Validate")) Run(() =>
                    {
                        CircuitSceneBuilder.ValidateAssets(recipe, CircuitLayout.Bake(recipe));
                        status = "Route and scenery valid. Build to test the race.";
                        InvalidatePreview();
                    });
                }
                EditorGUILayout.HelpBox(previewStatus, previewDirty || previewValid ? MessageType.Info : MessageType.Error);
                if (GUILayout.Button("Build playable scene", GUILayout.Height(28))) Run(() =>
                {
                    var path = CircuitSceneBuilder.ScenePath(recipe);
                    status = CircuitSceneBuilder.Build(recipe, path)
                        ? "Built " + path + ". Press Play to race."
                        : "Build cancelled. The generated circuit was not changed.";
                });
                var scenePath = CircuitSceneBuilder.ScenePath(recipe);
                using (new EditorGUI.DisabledScope(AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null))
                    if (GUILayout.Button("Open last built scene")) Run(() =>
                    {
                        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(scenePath);
                    });
                EditorGUILayout.HelpBox(status, error ? MessageType.Error : MessageType.Info);
                tab = GUILayout.Toolbar(tab, Tabs);
                scroll = EditorGUILayout.BeginScrollView(scroll);
                if (tab == 0) DrawRoute();
                else if (tab == 1) DrawScenery();
                else DrawProperties(SettingsFields);
                EditorGUILayout.EndScrollView();
                EditorGUILayout.HelpBox("Rebuild after editing. Recipe edits and extras survive; direct edits to the generated scene are replaced. Ctrl-Z / Ctrl-Y undo and redo edits.", MessageType.None);
            }
        }

        private void CreateRecipe(bool duplicate)
        {
            var path = EditorUtility.SaveFilePanelInProject("New circuit recipe", "Circuit_New", "asset", "Choose where to save this circuit.");
            if (string.IsNullOrEmpty(path)) return;
            // Never let choosing the source path overwrite an existing recipe or its GUID.
            path = AssetDatabase.GenerateUniqueAssetPath(path);
            var created = duplicate ? Instantiate(recipe) : CreateInstance<CircuitRecipe>();
            try
            {
                created.circuitName = Path.GetFileNameWithoutExtension(path).Replace('_', ' ');
                if (!duplicate)
                {
                    created.controlPoints = template == Template.SuburbSquare ? CircuitLayout.Square()
                        : CircuitLayout.Neighborhood(template == Template.SchoolRun);
                    created.palette = CircuitSceneBuilder.DefaultPalette();
                }
                AssetDatabase.CreateAsset(created, path);
                AssetDatabase.SaveAssetIfDirty(created);
            }
            catch { if (!EditorUtility.IsPersistent(created)) DestroyImmediate(created); throw; }
            SelectRecipe(created);
            Selection.activeObject = created;
            FrameRoute();
        }

        private void DrawRoute()
        {
            editRoute = EditorGUILayout.Toggle("Edit route in Scene view", editRoute);
            gridSize = EditorGUILayout.Slider("Grid (metres, 0 = off)", gridSize, 0, 10);
            var points = recipe.controlPoints;
            if (points == null || points.Length == 0)
            {
                EditorGUILayout.HelpBox("This recipe has no route. Create a new recipe from a template.", MessageType.Warning);
                return;
            }
            selectedPoint = Mathf.Clamp(selectedPoint, 0, points.Length - 1);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Previous")) selectedPoint = (selectedPoint + points.Length - 1) % points.Length;
                var index = EditorGUILayout.IntField("Point", selectedPoint);
                selectedPoint = Mathf.Clamp(index, 0, points.Length - 1);
                if (GUILayout.Button("Next")) selectedPoint = (selectedPoint + 1) % points.Length;
            }
            var point = points[selectedPoint];
            EditorGUI.BeginChangeCheck();
            var position = EditorGUILayout.Vector2Field("Position (X / Z)", new Vector2(point.position.x, point.position.z));
            var width = EditorGUILayout.Slider("Road width", point.width, 6, 18);
            bool checkpoint;
            using (new EditorGUI.DisabledScope(selectedPoint == 0))
                checkpoint = EditorGUILayout.Toggle(selectedPoint == 0 ? "Finish checkpoint" : "Checkpoint", point.checkpoint);
            if (EditorGUI.EndChangeCheck()) Edit("Edit circuit point", () => CircuitRouteEditing.SetPoint(recipe,
                selectedPoint, new Vector3(position.x, 0, position.y), width, checkpoint));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Insert point after")) Edit("Insert circuit point", () => selectedPoint = CircuitRouteEditing.InsertAfter(recipe, selectedPoint));
                using (new EditorGUI.DisabledScope(selectedPoint == 0))
                    if (GUILayout.Button("Delete point")) Edit("Delete circuit point", () =>
                    {
                        CircuitRouteEditing.RemoveAt(recipe, selectedPoint);
                        selectedPoint = Mathf.Min(selectedPoint, recipe.controlPoints.Length - 1);
                    });
            }
            EditorGUILayout.HelpBox("Click a numbered point in Scene view, then drag its handle. Cyan edges preview the actual road. Yellow crossbars mark gates; point 0 is the finish. Insertion also works on the last-to-first segment. Shortcut mouths follow inserted/deleted points automatically.", MessageType.None);
            SceneView.RepaintAll();
        }

        private void DrawScenery()
        {
            placeAssets = EditorGUILayout.Toggle("Paint extras (Shift-click)", placeAssets);
            EditorGUI.BeginChangeCheck();
            brush = (GameObject)EditorGUILayout.ObjectField("Prefab / model", brush, typeof(GameObject), false);
            brushYaw = EditorGUILayout.FloatField("Rotation", brushYaw);
            brushScale = EditorGUILayout.Slider("Scale", brushScale, .1f, 10);
            if (EditorGUI.EndChangeCheck()) RefreshBrush();
            if (placeAssets) EditorGUILayout.HelpBox("Shift-click the ground in Scene view. The footprint turns red where the road or shortcut needs clearance. Turn painting off to move orange extra handles. Rotation, scale and removal are in Extra Assets below.", MessageType.Info);
            DrawProperties(new[] { "palette", "extraAssets" });
        }

        private void DrawProperties(string[] fields)
        {
            var data = new SerializedObject(recipe);
            data.Update();
            foreach (var field in fields) EditorGUILayout.PropertyField(data.FindProperty(field), true);
            if (data.ApplyModifiedProperties()) { status = "Recipe changed. Rebuild to apply it to the race."; InvalidatePreview(); }
        }

        private void FrameRoute()
        {
            if (recipe == null || recipe.controlPoints == null || recipe.controlPoints.Length == 0) return;
            var bounds = new Bounds(recipe.controlPoints[0].position, Vector3.one * 30);
            foreach (var point in recipe.controlPoints) bounds.Encapsulate(point.position);
            var view = SceneView.lastActiveSceneView ?? GetWindow<SceneView>();
            view.LookAt(bounds.center, Quaternion.Euler(90, 0, 0), Mathf.Max(bounds.size.x, bounds.size.z) * .65f, true);
            view.Show();
            view.Focus();
        }

        private void SceneGui(SceneView view)
        {
            if (recipe == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            var points = recipe.controlPoints;
            if (points == null || points.Length == 0) return;
            using (new Handles.DrawingScope(Color.cyan))
            {
                if (previewValid && baked != null)
                {
                    Handles.DrawAAPolyLine(3, leftEdge);
                    Handles.DrawAAPolyLine(3, rightEdge);
                    Handles.color = new Color(.6f, .7f, .7f);
                    Handles.DrawAAPolyLine(1, centerLine);
                    for (var i = 0; i < baked.Length; i++)
                        if (baked[i].checkpoint)
                        {
                            Handles.color = i == 0 ? Color.green : Color.yellow;
                            var outward = (rightEdge[i] - leftEdge[i]).normalized * 3.2f;
                            Handles.DrawLine(leftEdge[i] - outward, rightEdge[i] + outward, 3);
                        }
                }
                for (var i = 0; i < points.Length; i++)
                {
                    Handles.color = i == selectedPoint ? Color.white : points[i].checkpoint ? Color.yellow : Color.cyan;
                    Handles.DrawDottedLine(points[i].position, points[(i + 1) % points.Length].position, 5);
                    Handles.Label(points[i].position + Vector3.up, i == 0 ? "0 FINISH →" : $"{i}" + (points[i].checkpoint ? " CP" : ""));
                    if (!editRoute || tab != 0) continue;
                    var size = HandleUtility.GetHandleSize(points[i].position) * .08f;
                    if (i != selectedPoint && Handles.Button(points[i].position, Quaternion.identity, size, size, Handles.SphereHandleCap))
                    { selectedPoint = i; Repaint(); }
                    if (i != selectedPoint) continue;
                    EditorGUI.BeginChangeCheck();
                    var moved = Handles.PositionHandle(points[i].position, Quaternion.identity);
                    if (EditorGUI.EndChangeCheck())
                    {
                        var index = i;
                        Edit("Move circuit point", () => CircuitRouteEditing.SetPoint(recipe, index, Snap(moved), points[index].width, points[index].checkpoint));
                    }
                }
                if (recipe.drivewayShortcut && recipe.shortcutStartControl >= 0 && recipe.shortcutEndControl >= 0
                    && recipe.shortcutStartControl < points.Length && recipe.shortcutEndControl < points.Length)
                {
                    Handles.color = new Color(1, .6f, .2f);
                    Handles.DrawDottedLine(points[recipe.shortcutStartControl].position, points[recipe.shortcutEndControl].position, 3);
                }
                DrawExtras();
                if (tab == 1 && placeAssets) PaintExtra(view);
            }
        }

        private void DrawExtras()
        {
            if (recipe.extraAssets == null) return;
            for (var i = 0; i < recipe.extraAssets.Length; i++)
            {
                var extra = recipe.extraAssets[i];
                if (extra == null) continue;
                Handles.color = new Color(.9f, .5f, .15f);
                Handles.DrawWireDisc(extra.position, Vector3.up, 1);
                Handles.Label(extra.position, extra.prefab == null ? "Missing extra" : extra.prefab.name);
                if (tab != 1 || placeAssets) continue;
                EditorGUI.BeginChangeCheck();
                var moved = Handles.FreeMoveHandle(extra.position, HandleUtility.GetHandleSize(extra.position) * .06f, Vector3.one * gridSize, Handles.CubeHandleCap);
                if (EditorGUI.EndChangeCheck()) Edit("Move extra asset", () => extra.position = Snap(moved));
            }
        }

        private void RefreshBrush()
        {
            brushValid = brush != null && EditorUtility.IsPersistent(brush)
                && brush.GetComponentsInChildren<Renderer>(true).Length > 0
                && CircuitLayout.Finite(brushYaw) && CircuitLayout.Finite(brushScale) && brushScale >= .1f && brushScale <= 10;
            if (brushValid) brushBounds = CircuitSceneBuilder.ModelBounds(brush, brushScale, brushYaw);
        }

        private void PaintExtra(SceneView view)
        {
            var evt = Event.current;
            if (!brushValid || !evt.shift || evt.alt) return;
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            var ray = HandleUtility.GUIPointToWorldRay(evt.mousePosition);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out var distance)) return;
            var hit = Snap(ray.GetPoint(distance));
            var center = hit + new Vector3(brushBounds.center.x, 0, brushBounds.center.z);
            var radius = new Vector2(brushBounds.extents.x, brushBounds.extents.z).magnitude;
            var clear = previewValid && baked != null && CircuitLayout.ClearsRoad(center, radius, baked)
                && CircuitLayout.ClearsShortcut(center, radius, recipe);
            Handles.color = clear ? Color.green : Color.red;
            Handles.DrawWireCube(center + Vector3.up * brushBounds.extents.y, brushBounds.size);
            if (evt.type == EventType.MouseDown && evt.button == 0)
            {
                if (clear) Edit("Place circuit extra", () =>
                {
                    var extras = recipe.extraAssets ?? Array.Empty<CircuitPlacement>();
                    Array.Resize(ref extras, extras.Length + 1);
                    extras[extras.Length - 1] = new CircuitPlacement { prefab = brush, position = hit, yaw = brushYaw, scale = brushScale };
                    recipe.extraAssets = extras;
                });
                else { error = true; status = "Placement blocked. Keep the footprint clear of the road/shortcut and fix any route errors first."; Repaint(); }
                evt.Use();
            }
            if (evt.type == EventType.MouseMove) view.Repaint();
        }

        private Vector3 Snap(Vector3 position)
        {
            position.y = 0;
            if (gridSize > .001f)
            {
                position.x = Mathf.Round(position.x / gridSize) * gridSize;
                position.z = Mathf.Round(position.z / gridSize) * gridSize;
            }
            return position;
        }

        private void Edit(string label, Action action) => Run(() =>
        {
            Undo.RecordObject(recipe, label);
            action();
            EditorUtility.SetDirty(recipe);
            status = "Recipe changed. Rebuild to apply it to the race.";
            InvalidatePreview();
        });

        private void Run(Action action)
        {
            try { error = false; action(); }
            catch (Exception exception) { error = true; status = exception.Message; Debug.LogWarning("[Circuit Builder] " + exception.Message); }
        }
    }
}
