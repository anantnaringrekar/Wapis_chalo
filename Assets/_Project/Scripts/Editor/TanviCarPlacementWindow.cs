using UnityEditor;
using UnityEngine;

namespace WapisChalo.EditorTools
{
    /// <summary>
    /// Editor-only helper for placing the static Tanvi model inside the Impala.
    /// Drop into Assets/_Project/Scripts/Editor/ and open:
    /// Wapis Chalo -> Tanvi -> Car Placement Window
    /// </summary>
    public sealed class TanviCarPlacementWindow : EditorWindow
    {
        private enum SeatLocation
        {
            RearLeftWindow,
            RearRightWindow,
            RearMiddle,
            FrontPassenger
        }

        [SerializeField] private GameObject _carRoot;
        [SerializeField] private GameObject _tanvi;
        [SerializeField] private SeatLocation _seat = SeatLocation.RearLeftWindow;
        [SerializeField] private float _standingHeight = 1.62f;
        [SerializeField] private float _seatedHeadTopY = 1.28f;
        [SerializeField] private float _yawDegrees = -90f; // Model faces local +X; -90 turns her toward car +Z.
        [SerializeField] private Vector3 _fineOffset = Vector3.zero;

        private GameObject _createdOrPlacedInstance;

        [MenuItem("Wapis Chalo/Tanvi/Car Placement Window")]
        private static void OpenWindow()
        {
            TanviCarPlacementWindow window = GetWindow<TanviCarPlacementWindow>();
            window.titleContent = new GUIContent("Tanvi Car Placement");
            window.minSize = new Vector2(340f, 360f);
            window.AutoFindReferences();
            window.Show();
        }

        private void OnEnable()
        {
            AutoFindReferences();
        }

        private void AutoFindReferences()
        {
            if (_carRoot == null)
            {
                GameObject found = GameObject.Find("Car_Hatchback");
                if (found == null) found = GameObject.Find("car_Impala_Chevy-bind");
                if (found == null)
                {
                    GameObject[] all = FindObjectsByType<GameObject>(FindObjectsSortMode.None);
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i].name.ToLowerInvariant().Contains("impala"))
                        {
                            found = all[i];
                            break;
                        }
                    }
                }
                _carRoot = found;
            }

            if (_tanvi == null)
            {
                GameObject[] sceneObjects = FindObjectsByType<GameObject>(FindObjectsSortMode.None);
                for (int i = 0; i < sceneObjects.Length; i++)
                {
                    string n = sceneObjects[i].name.ToLowerInvariant();
                    if (n.StartsWith("tanvi") && !n.Contains("seat") && !n.Contains("camera"))
                    {
                        _tanvi = sceneObjects[i];
                        break;
                    }
                }
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("References", EditorStyles.boldLabel);
            _carRoot = (GameObject)EditorGUILayout.ObjectField("Car Root", _carRoot, typeof(GameObject), true);
            _tanvi = (GameObject)EditorGUILayout.ObjectField("Tanvi (scene or asset)", _tanvi, typeof(GameObject), true);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Auto-Find In Open Scene")) AutoFindReferences();
            if (GUILayout.Button("Select Current Scene Object")) SelectInstance();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Seat & Pose Fit (for unrigged static mesh)", EditorStyles.boldLabel);
            _seat = (SeatLocation)EditorGUILayout.EnumPopup("Seat", _seat);
            _standingHeight = EditorGUILayout.FloatField("Standing Height (m)", _standingHeight);
            _seatedHeadTopY = EditorGUILayout.FloatField("Seated Head Top Y (car local)", _seatedHeadTopY);
            _yawDegrees = EditorGUILayout.FloatField("Model Yaw (degrees)", _yawDegrees);
            _fineOffset = EditorGUILayout.Vector3Field("Fine Offset (car local)", _fineOffset);

            EditorGUILayout.Space(4f);
            EditorGUILayout.HelpBox(
                "Your Tanvi GLB is a static unrigged mesh with its pivot near body center. " +
                "This aligns her head top to the seat and scales her to real height, but CANNOT bend her legs. " +
                "Car forward is +Z and car left is -X. TanviSeat (-0.5, 1.3, -0.7) is an eye/camera anchor, not a feet pivot.",
                MessageType.Info);

            EditorGUILayout.Space(6f);
            EditorGUI.BeginDisabledGroup(_tanvi == null);
            if (GUILayout.Button("Place / Reposition Tanvi In Car", GUILayout.Height(32f)))
            {
                PlaceTanvi();
            }
            EditorGUI.EndDisabledGroup();

            if (GUILayout.Button("Reset Fine Offset"))
            {
                _fineOffset = Vector3.zero;
                PlaceTanvi();
            }
        }

        private Vector2 GetSeatXZ()
        {
            switch (_seat)
            {
                case SeatLocation.RearLeftWindow: return new Vector2(-0.48f, -0.70f);
                case SeatLocation.RearRightWindow: return new Vector2(0.48f, -0.70f);
                case SeatLocation.RearMiddle: return new Vector2(0f, -0.72f);
                case SeatLocation.FrontPassenger: return new Vector2(0.48f, 0.20f);
                default: return new Vector2(-0.48f, -0.70f);
            }
        }

        private void PlaceTanvi()
        {
            if (_tanvi == null)
            {
                EditorUtility.DisplayDialog("Tanvi Placement", "Assign Tanvi (a scene instance or the imported GLB asset) first.", "OK");
                return;
            }

            GameObject instance;
            if (EditorUtility.IsPersistent(_tanvi))
            {
                // Dragged from Project window: instantiate an editable scene copy.
                GameObject prefabCopy = PrefabUtility.InstantiatePrefab(_tanvi) as GameObject;
                instance = prefabCopy != null ? prefabCopy : Instantiate(_tanvi);
                Undo.RegisterCreatedObjectUndo(instance, "Place Tanvi In Car");
                instance.name = "Tanvi_SeatVisual";
            }
            else
            {
                instance = _tanvi;
                Undo.RecordObject(instance.transform, "Place Tanvi In Car");
            }

            _createdOrPlacedInstance = instance;
            Transform parent = _carRoot != null ? _carRoot.transform : null;
            Undo.SetTransformParent(instance.transform, parent, "Parent Tanvi To Car");

            // Reset transform before measuring so previous placement does not compound.
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.Euler(0f, _yawDegrees, 0f);
            instance.transform.localScale = Vector3.one;

            Bounds localBounds = MeasureInRootSpace(instance);
            float parentScaleY = parent != null ? Mathf.Abs(parent.lossyScale.y) : 1f;
            if (parentScaleY < 0.0001f) parentScaleY = 1f;

            float safeHeight = Mathf.Max(0.1f, localBounds.size.y);
            float scale = (_standingHeight / parentScaleY) / safeHeight;
            instance.transform.localScale = Vector3.one * scale;

            Vector2 seatXZ = GetSeatXZ();
            Vector3 localPos = new Vector3(
                seatXZ.x - localBounds.center.x * scale + _fineOffset.x,
                _seatedHeadTopY - localBounds.max.y * scale + _fineOffset.y,
                seatXZ.y - localBounds.center.z * scale + _fineOffset.z
            );
            instance.transform.localPosition = localPos;

            EditorUtility.SetDirty(instance);
            if (instance.scene.IsValid() && !Application.isPlaying)
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(instance.scene);
            }

            Selection.activeGameObject = instance;
            SceneView.RepaintAll();
            Debug.Log(
                $"[Tanvi Placement] Placed '{instance.name}' at car-local position {localPos}, " +
                $"uniform scale {scale:F3}, yaw {_yawDegrees} deg. " +
                "Note: CabinCast also spawns primitive Aaji/Chinu/Baba figures at Play time.",
                instance);
        }

        private static Bounds MeasureInRootSpace(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bool initialized = false;
            Bounds combined = new Bounds();

            for (int i = 0; i < renderers.Length; i++)
            {
                Bounds wb = renderers[i].bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 worldCorner = new Vector3(
                        (c & 1) == 0 ? wb.min.x : wb.max.x,
                        (c & 2) == 0 ? wb.min.y : wb.max.y,
                        (c & 4) == 0 ? wb.min.z : wb.max.z);
                    Vector3 localPoint = root.transform.InverseTransformPoint(worldCorner);
                    if (!initialized)
                    {
                        combined = new Bounds(localPoint, Vector3.zero);
                        initialized = true;
                    }
                    else
                    {
                        combined.Encapsulate(localPoint);
                    }
                }
            }

            if (!initialized)
            {
                Debug.LogWarning("[Tanvi Placement] No renderers found on Tanvi; using default 1m bounds.");
                return new Bounds(Vector3.zero, Vector3.one);
            }
            return combined;
        }

        private void SelectInstance()
        {
            if (_createdOrPlacedInstance != null)
            {
                Selection.activeGameObject = _createdOrPlacedInstance;
                if (SceneView.lastActiveSceneView != null)
                    SceneView.lastActiveSceneView.FrameSelected();
                return;
            }

            if (_tanvi != null && !_tanvi.Equals(null) && !EditorUtility.IsPersistent(_tanvi))
            {
                Selection.activeGameObject = _tanvi;
                if (SceneView.lastActiveSceneView != null)
                    SceneView.lastActiveSceneView.FrameSelected();
            }
        }
    }
}
