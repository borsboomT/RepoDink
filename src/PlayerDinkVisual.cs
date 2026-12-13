using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RepoDink
{
    public class PlayerDinkVisual : MonoBehaviour
    {
        public static readonly List<PlayerDinkVisual> ActiveVisuals = new List<PlayerDinkVisual>();

        private const int NodeCount = 16;

        public PlayerAvatar Avatar => _avatar;

        private PlayerAvatarVisuals _visuals;
        private PlayerAvatar _avatar;
        private Transform _pelvisAnchor;
        private GameObject _worldRigRoot;

        private Transform _leftBall;
        private Transform _rightBall;
        private Transform _tipMesh;
        private MeshRenderer _tipRenderer;
        private Transform[] _segmentMeshes;
        private MeshRenderer[] _allRenderers;

        private Vector3[] _nodes;
        private Vector3[] _prevNodes;
        private float[] _groundHeights;
        private bool[] _groundedFlags;

        private Material _shaftMat;
        private Material _tipMat;
        private Material _dustMat;
        private ParticleSystem _dragDust;
        private bool _usingBodyMaterial;

        private int _currentLevel;
        private float _displayedLength;
        private float _displayedRadius;
        private float _popTimer;
        private float _levelPollTimer;
        private float _colorRefreshTimer;
        private Vector3 _lastAnchorPos;
        private Vector3 _lastAnchorOffset;
        private bool _setupDone;

        public void Setup(PlayerAvatarVisuals visuals)
        {
            if (_setupDone || visuals == null)
            {
                return;
            }

            _visuals = visuals;
            _avatar = visuals.playerAvatar;

            if (_visuals.isMenuAvatar && !DinkConfig.ShowOnMenuAvatar.Value)
            {
                Destroy(this);
                return;
            }

            Transform anchorParent = _visuals.legTwistTransform != null
                ? _visuals.legTwistTransform
                : (_visuals.animBotRoot != null
                    ? _visuals.animBotRoot.transform
                    : (_visuals.meshParent != null ? _visuals.meshParent.transform : _visuals.transform));

            Vector3 localPelvis = ComputeLocalPelvisPosition(_visuals);
            Vector3 worldPelvis = _visuals.transform.TransformPoint(localPelvis);

            GameObject anchorObj = new GameObject("RepoDink_PelvisAnchor");
            _pelvisAnchor = anchorObj.transform;
            _pelvisAnchor.SetParent(anchorParent, false);
            _pelvisAnchor.position = worldPelvis;
            _pelvisAnchor.rotation = _visuals.transform.rotation;

            _worldRigRoot = new GameObject("RepoDink_WorldRig");
            _worldRigRoot.transform.SetParent(_visuals.transform, false);

            CreateMaterials();
            BuildMeshes();
            BuildDragDust();

            _nodes = new Vector3[NodeCount];
            _prevNodes = new Vector3[NodeCount];
            _groundHeights = new float[NodeCount];
            _groundedFlags = new bool[NodeCount];

            _displayedLength = DinkConfig.BaseLength.Value;
            _displayedRadius = DinkConfig.BaseRadius.Value;
            _lastAnchorOffset = new Vector3(
                DinkConfig.AnchorOffsetX.Value,
                DinkConfig.AnchorOffsetY.Value,
                DinkConfig.AnchorOffsetZ.Value
            );

            Vector3 initialAnchorPos = GetEffectiveAnchorPos();
            _lastAnchorPos = initialAnchorPos;
            ResetChain(initialAnchorPos, _pelvisAnchor.forward, _displayedLength);

            if (!ActiveVisuals.Contains(this))
            {
                ActiveVisuals.Add(this);
            }

            _setupDone = true;
            SyncLevelFromStats(animate: false);
        }

        private void OnDestroy()
        {
            ActiveVisuals.Remove(this);

            if (_worldRigRoot != null)
            {
                Destroy(_worldRigRoot);
            }

            if (_pelvisAnchor != null)
            {
                Destroy(_pelvisAnchor.gameObject);
            }

            if (_shaftMat != null)
            {
                Destroy(_shaftMat);
            }

            if (_tipMat != null)
            {
                Destroy(_tipMat);
            }

            if (_dustMat != null)
            {
                Destroy(_dustMat);
            }
        }

        public void SyncLevelFromStats(bool animate)
        {
            int level = DinkUpgradeManager.GetDinkLevel(_avatar);
            SetLevel(level, animate);
        }

        public void SetLevel(int level, bool animate)
        {
            int clamped = Mathf.Max(0, level);
            if (animate && clamped > _currentLevel)
            {
                _popTimer = 0.45f;
            }

            _currentLevel = clamped;
        }

        private Vector3 ComputeLocalPelvisPosition(PlayerAvatarVisuals visuals)
        {
            if (visuals.meshParent != null)
            {
                Renderer[] renderers = visuals.meshParent.GetComponentsInChildren<Renderer>(true);
                bool hasBounds = false;
                Bounds localBounds = default;

                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null || r is ParticleSystemRenderer)
                    {
                        continue;
                    }

                    Bounds wb = r.bounds;
                    if (wb.size.sqrMagnitude < 0.0001f)
                    {
                        continue;
                    }

                    Vector3 c = visuals.transform.InverseTransformPoint(wb.center);
                    Vector3 e = wb.extents;
                    Bounds b = new Bounds(c, e * 2f);

                    if (!hasBounds)
                    {
                        localBounds = b;
                        hasBounds = true;
                    }
                    else
                    {
                        localBounds.Encapsulate(b);
                    }
                }

                if (hasBounds)
                {
                    float localY = localBounds.min.y + localBounds.size.y * 0.30f;
                    float localZ = Mathf.Clamp(localBounds.size.z * 0.42f, 0.12f, 0.28f);
                    return new Vector3(0f, localY, localZ);
                }
            }

            return new Vector3(0f, 0.34f, 0.18f);
        }

        private Vector3 GetEffectiveAnchorPos()
        {
            return _pelvisAnchor.position
                + _pelvisAnchor.right * DinkConfig.AnchorOffsetX.Value
                + _pelvisAnchor.up * DinkConfig.AnchorOffsetY.Value
                + _pelvisAnchor.forward * DinkConfig.AnchorOffsetZ.Value;
        }

        private PlayerMaterial FindTintablePlayerMaterial()
        {
            PlayerCosmetics cosmetics = _visuals != null ? _visuals.playerCosmetics : null;
            if (cosmetics == null || cosmetics.playerMaterials == null)
            {
                return null;
            }

            PlayerMaterial tintableFallback = null;
            PlayerMaterial anyFallback = null;

            for (int i = 0; i < cosmetics.playerMaterials.Count; i++)
            {
                PlayerMaterial pm = cosmetics.playerMaterials[i];
                if (pm == null || pm.material == null)
                {
                    continue;
                }

                if (pm.tintable &&
                    (pm.cosmeticType == SemiFunc.CosmeticType.BodyBottomMesh ||
                     pm.cosmeticType == SemiFunc.CosmeticType.BodyTopMesh))
                {
                    return pm;
                }

                if (pm.tintable && tintableFallback == null)
                {
                    tintableFallback = pm;
                }

                if (anyFallback == null)
                {
                    anyFallback = pm;
                }
            }

            return tintableFallback ?? anyFallback;
        }

        private void CreateMaterials()
        {
            PlayerMaterial bodyPm = FindTintablePlayerMaterial();
            Material sourceMat = bodyPm != null ? bodyPm.material : null;
            _usingBodyMaterial = sourceMat != null;

            if (sourceMat == null && _visuals.meshParent != null)
            {
                MeshRenderer[] mrs = _visuals.meshParent.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    if (mrs[i] == null || mrs[i].sharedMaterial == null)
                    {
                        continue;
                    }

                    Material candidate = mrs[i].sharedMaterial;
                    if (candidate.HasProperty("_AlbedoColor") ||
                        candidate.HasProperty("_BaseColor") ||
                        candidate.HasProperty("_Color"))
                    {
                        sourceMat = candidate;
                        break;
                    }
                }
            }

            Shader fallbackShader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            _shaftMat = sourceMat != null ? new Material(sourceMat) : new Material(fallbackShader);
            _tipMat = sourceMat != null ? new Material(sourceMat) : new Material(fallbackShader);

            RefreshMaterialColors();
        }

        private void TryUpgradeToBodyMaterial()
        {
            if (_usingBodyMaterial)
            {
                return;
            }

            PlayerMaterial bodyPm = FindTintablePlayerMaterial();
            if (bodyPm == null || bodyPm.material == null)
            {
                return;
            }

            Material oldShaft = _shaftMat;
            Material oldTip = _tipMat;

            _shaftMat = new Material(bodyPm.material);
            _tipMat = new Material(bodyPm.material);
            _usingBodyMaterial = true;

            if (_allRenderers != null)
            {
                for (int i = 0; i < _allRenderers.Length; i++)
                {
                    MeshRenderer mr = _allRenderers[i];
                    if (mr != null)
                    {
                        mr.sharedMaterial = mr == _tipRenderer ? _tipMat : _shaftMat;
                    }
                }
            }

            if (oldShaft != null)
            {
                Destroy(oldShaft);
            }

            if (oldTip != null)
            {
                Destroy(oldTip);
            }
        }

        private void RefreshMaterialColors()
        {
            TryUpgradeToBodyMaterial();
            GetConfiguredColors(out Color shaftColor, out Color tipColor);
            ApplyColor(_shaftMat, shaftColor);
            ApplyColor(_tipMat, tipColor);
        }

        private bool TryReadPlayerBodyColor(out Color bodyColor)
        {
            PlayerMaterial pm = FindTintablePlayerMaterial();
            if (pm != null && pm.material != null)
            {
                Material mat = pm.material;
                Color c = default;
                bool hasColor = false;

                if (mat.HasProperty("_AlbedoColor"))
                {
                    c = mat.GetColor("_AlbedoColor");
                    hasColor = true;
                }
                else if (mat.HasProperty("_BaseColor"))
                {
                    c = mat.GetColor("_BaseColor");
                    hasColor = true;
                }
                else if (mat.HasProperty("_Color"))
                {
                    c = mat.GetColor("_Color");
                    hasColor = true;
                }

                if (hasColor && c.a > 0.01f && (Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > 0.001f || c.a > 0.5f))
                {
                    bodyColor = c;
                    return true;
                }
            }

            if (_avatar != null)
            {
                Color c = SemiFunc.PlayerGetColorMain(_avatar);
                if (c.a > 0.01f && (Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > 0.001f || c.a > 0.5f))
                {
                    bodyColor = c;
                    return true;
                }
            }

            bodyColor = default;
            return false;
        }

        private void GetConfiguredColors(out Color shaftColor, out Color tipColor)
        {
            switch (DinkConfig.ColorMode.Value)
            {
                case DinkColorMode.MatchPlayerColor:
                    if (!TryReadPlayerBodyColor(out Color main))
                    {
                        main = new Color(0.91f, 0.70f, 0.60f, 1f);
                    }
                    shaftColor = main;
                    tipColor = Color.Lerp(main, Color.white, 0.18f);
                    return;

                case DinkColorMode.CustomColor:
                    shaftColor = ParseHexOrDefault(DinkConfig.CustomShaftColorHex.Value, new Color(0.91f, 0.70f, 0.60f, 1f));
                    tipColor = ParseHexOrDefault(DinkConfig.CustomTipColorHex.Value, new Color(0.85f, 0.53f, 0.53f, 1f));
                    return;

                default:
                    shaftColor = new Color(0.91f, 0.70f, 0.60f, 1f);
                    tipColor = new Color(0.84f, 0.52f, 0.54f, 1f);
                    return;
            }
        }

        private static Color ParseHexOrDefault(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color parsed))
            {
                return parsed;
            }

            return fallback;
        }

        private static void ApplyColor(Material mat, Color color)
        {
            if (mat == null)
            {
                return;
            }

            if (mat.HasProperty("_AlbedoColor"))
            {
                mat.SetColor("_AlbedoColor", color);
            }

            if (mat.HasProperty("_FresnelColor"))
            {
                mat.SetColor("_FresnelColor", Color.Lerp(color, Color.white, 0.25f));
            }

            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }

            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", Color.black);
            }
        }

        private void BuildMeshes()
        {
            List<MeshRenderer> renderers = new List<MeshRenderer>(NodeCount + 3);

            _leftBall = CreatePrimitive(PrimitiveType.Sphere, "LeftBall", _shaftMat, renderers);
            _rightBall = CreatePrimitive(PrimitiveType.Sphere, "RightBall", _shaftMat, renderers);

            _segmentMeshes = new Transform[NodeCount - 1];
            for (int i = 0; i < _segmentMeshes.Length; i++)
            {
                _segmentMeshes[i] = CreatePrimitive(PrimitiveType.Cylinder, $"Segment_{i}", _shaftMat, renderers);
            }

            _tipMesh = CreatePrimitive(PrimitiveType.Sphere, "Tip", _tipMat, renderers);
            _tipRenderer = _tipMesh.GetComponent<MeshRenderer>();
            _allRenderers = renderers.ToArray();
        }

        private Transform CreatePrimitive(PrimitiveType type, string objectName, Material mat, List<MeshRenderer> renderers)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = objectName;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                DestroyImmediate(col);
            }

            go.transform.SetParent(_worldRigRoot.transform, false);

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.receiveShadows = true;
                renderers.Add(mr);
            }

            return go.transform;
        }

        private void BuildDragDust()
        {
            GameObject dustObj = new GameObject("DragDust");
            dustObj.transform.SetParent(_worldRigRoot.transform, false);

            _dragDust = dustObj.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = _dragDust.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startColor = new Color(0.68f, 0.64f, 0.58f, 0.45f);
            main.gravityModifier = 0.25f;
            main.maxParticles = 64;

            ParticleSystem.EmissionModule emission = _dragDust.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = _dragDust.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.05f;

            ParticleSystemRenderer psr = dustObj.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Shader particleShader = Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
                if (particleShader != null)
                {
                    _dustMat = new Material(particleShader);
                    ApplyColor(_dustMat, new Color(0.75f, 0.72f, 0.68f, 0.45f));
                    psr.sharedMaterial = _dustMat;
                }
                else
                {
                    psr.sharedMaterial = _shaftMat;
                }
            }
        }

        private void ResetChain(Vector3 anchorPos, Vector3 forward, float totalLength)
        {
            Vector3 fwd = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
            float segLen = totalLength / (NodeCount - 1);

            for (int i = 0; i < NodeCount; i++)
            {
                float t = (float)i / (NodeCount - 1);
                Vector3 dir = Vector3.Slerp(fwd, Vector3.down, Mathf.Clamp01(t * 1.15f)).normalized;
                Vector3 pos = i == 0 ? anchorPos : _nodes[i - 1] + dir * segLen;
                _nodes[i] = pos;
                _prevNodes[i] = pos;
            }
        }

        private void LateUpdate()
        {
            if (!_setupDone || _pelvisAnchor == null || _worldRigRoot == null || _visuals == null)
            {
                return;
            }

            _levelPollTimer += Time.deltaTime;
            if (_levelPollTimer >= 0.5f)
            {
                _levelPollTimer = 0f;
                int polled = DinkUpgradeManager.GetDinkLevel(_avatar);
                if (polled != _currentLevel)
                {
                    SetLevel(polled, animate: polled > _currentLevel);
                }
            }

            _colorRefreshTimer += Time.deltaTime;
            if (_colorRefreshTimer >= 0.25f)
            {
                _colorRefreshTimer = 0f;
                RefreshMaterialColors();
            }

            Vector3 currentAnchorOffset = new Vector3(
                DinkConfig.AnchorOffsetX.Value,
                DinkConfig.AnchorOffsetY.Value,
                DinkConfig.AnchorOffsetZ.Value
            );
            if ((currentAnchorOffset - _lastAnchorOffset).sqrMagnitude > 0.000001f)
            {
                Vector3 deltaLocal = currentAnchorOffset - _lastAnchorOffset;
                Vector3 deltaWorld = _pelvisAnchor.right * deltaLocal.x
                    + _pelvisAnchor.up * deltaLocal.y
                    + _pelvisAnchor.forward * deltaLocal.z;
                for (int i = 0; i < NodeCount; i++)
                {
                    _nodes[i] += deltaWorld;
                    _prevNodes[i] += deltaWorld;
                }
                _lastAnchorOffset = currentAnchorOffset;
            }

            bool shouldHide = (_visuals.meshParent != null && !_visuals.meshParent.activeInHierarchy) ||
                              (_avatar != null && (_avatar.isDisabled || _avatar.deadSet));

            if (shouldHide)
            {
                if (_worldRigRoot.activeSelf)
                {
                    _worldRigRoot.SetActive(false);
                }
                return;
            }

            if (!_worldRigRoot.activeSelf)
            {
                _worldRigRoot.SetActive(true);
            }

            UpdateVisibilityMode();

            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            if (dt <= 0.0001f)
            {
                return;
            }

            float targetLength = Mathf.Min(
                DinkConfig.MaxVisualLength.Value,
                DinkConfig.BaseLength.Value + _currentLevel * DinkConfig.LengthPerUpgrade.Value
            );
            float targetRadius = Mathf.Min(
                DinkConfig.BaseRadius.Value * 3f,
                DinkConfig.BaseRadius.Value + _currentLevel * DinkConfig.RadiusPerUpgrade.Value
            );

            _displayedLength = Mathf.Lerp(_displayedLength, targetLength, dt * 7f);
            _displayedRadius = Mathf.Lerp(_displayedRadius, targetRadius, dt * 7f);

            float renderRadius = _displayedRadius;
            if (_popTimer > 0f)
            {
                _popTimer = Mathf.Max(0f, _popTimer - dt);
                float pop = Mathf.Sin((_popTimer / 0.45f) * Mathf.PI) * 0.25f;
                renderRadius *= 1f + pop;
            }

            SimulateVerletChain(dt, _displayedLength, renderRadius);
            UpdateVisualTransforms(renderRadius);
            UpdateDragDust(dt);
        }

        private void UpdateVisibilityMode()
        {
            ShadowCastingMode mode = (_avatar != null && _avatar.isLocal && !DinkConfig.VisibleInFirstPerson.Value)
                ? ShadowCastingMode.ShadowsOnly
                : ShadowCastingMode.On;

            for (int i = 0; i < _allRenderers.Length; i++)
            {
                MeshRenderer mr = _allRenderers[i];
                if (mr != null && mr.shadowCastingMode != mode)
                {
                    mr.shadowCastingMode = mode;
                }
            }
        }

        private void SimulateVerletChain(float dt, float totalLength, float radius)
        {
            Vector3 anchorPos = GetEffectiveAnchorPos();
            Vector3 anchorForward = _pelvisAnchor.forward;

            if ((anchorPos - _nodes[0]).sqrMagnitude > 4.0f)
            {
                ResetChain(anchorPos, anchorForward, totalLength);
            }

            float segLen = totalLength / (NodeCount - 1);
            LayerMask floorMask = SemiFunc.LayerMaskGetVisionObstruct();
            if (floorMask.value == 0)
            {
                floorMask = Physics.DefaultRaycastLayers;
            }

            float fallbackFloorY = _visuals.isMenuAvatar
                ? anchorPos.y - 1.5f
                : (_avatar != null ? _avatar.transform.position.y : anchorPos.y - 0.35f);

            _groundHeights[0] = fallbackFloorY;
            _groundedFlags[0] = false;

            for (int i = 1; i < NodeCount; i++)
            {
                float groundY = fallbackFloorY;
                if (!_visuals.isMenuAvatar)
                {
                    Vector3 rayOrigin = _nodes[i] + Vector3.up * 0.6f;
                    if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 2.5f, floorMask, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.point.y <= anchorPos.y + 0.15f)
                        {
                            groundY = hit.point.y;
                        }
                    }
                }

                _groundHeights[i] = groundY;
                bool grounded = !_visuals.isMenuAvatar && _nodes[i].y <= groundY + radius + 0.025f;
                _groundedFlags[i] = grounded;

                float damping = grounded ? 0.68f : 0.92f;
                Vector3 velocity = (_nodes[i] - _prevNodes[i]) * damping;
                _prevNodes[i] = _nodes[i];

                Vector3 accel = Vector3.down * 14.0f;
                if (i == 1)
                {
                    accel += anchorForward * 2.5f;
                }
                else if (i == 2)
                {
                    accel += anchorForward * 1.0f;
                }

                _nodes[i] += velocity + accel * (dt * dt);
            }

            for (int iter = 0; iter < 5; iter++)
            {
                _nodes[0] = anchorPos;

                Vector3 minNode1 = anchorPos + anchorForward * (segLen * 0.45f);
                if (Vector3.Dot(_nodes[1] - anchorPos, anchorForward) < segLen * 0.35f)
                {
                    _nodes[1] = Vector3.Lerp(_nodes[1], minNode1, 0.35f);
                }

                for (int i = 1; i < NodeCount; i++)
                {
                    Vector3 delta = _nodes[i] - _nodes[i - 1];
                    float dist = delta.magnitude;
                    if (dist > 0.0001f)
                    {
                        float diff = (dist - segLen) / dist;
                        if (i == 1)
                        {
                            _nodes[i] -= delta * diff;
                        }
                        else
                        {
                            _nodes[i - 1] += delta * (diff * 0.35f);
                            _nodes[i] -= delta * (diff * 0.65f);
                        }
                    }
                    else
                    {
                        _nodes[i] = _nodes[i - 1] + Vector3.down * segLen;
                    }

                    if (!_visuals.isMenuAvatar)
                    {
                        float minY = _groundHeights[i] + radius;
                        if (_nodes[i].y < minY)
                        {
                            _nodes[i].y = minY;
                        }
                    }
                }
            }
        }

        private void UpdateVisualTransforms(float radius)
        {
            Vector3 anchorPos = GetEffectiveAnchorPos();
            Vector3 anchorForward = _pelvisAnchor.forward;
            Vector3 anchorUp = _pelvisAnchor.up;
            Vector3 anchorRight = _pelvisAnchor.right;

            Vector3 ballBase = anchorPos - anchorUp * (radius * 1.15f) - anchorForward * (radius * 0.25f);
            Vector3 ballScale = Vector3.one * (radius * 2.15f);

            _leftBall.position = ballBase - anchorRight * (radius * 0.78f);
            _leftBall.localScale = ballScale;

            _rightBall.position = ballBase + anchorRight * (radius * 0.78f);
            _rightBall.localScale = ballScale;

            Vector3 lastDir = anchorForward;
            for (int i = 0; i < _segmentMeshes.Length; i++)
            {
                Vector3 a = _nodes[i];
                Vector3 b = _nodes[i + 1];
                Vector3 delta = b - a;
                float dist = delta.magnitude;

                Transform seg = _segmentMeshes[i];
                seg.position = (a + b) * 0.5f;

                if (dist > 0.0001f)
                {
                    lastDir = delta / dist;
                    seg.rotation = Quaternion.FromToRotation(Vector3.up, lastDir);
                }

                seg.localScale = new Vector3(radius * 2f, Mathf.Max(dist, 0.001f) * 0.58f, radius * 2f);
            }

            _tipMesh.position = _nodes[NodeCount - 1];
            _tipMesh.rotation = Quaternion.FromToRotation(Vector3.up, lastDir);
            _tipMesh.localScale = new Vector3(radius * 2.3f, radius * 2.6f, radius * 2.3f);
        }

        private void UpdateDragDust(float dt)
        {
            Vector3 anchorPos = GetEffectiveAnchorPos();
            float moveSpeed = (anchorPos - _lastAnchorPos).magnitude / Mathf.Max(dt, 0.001f);
            _lastAnchorPos = anchorPos;

            if (_dragDust == null)
            {
                return;
            }

            ParticleSystem.EmissionModule emission = _dragDust.emission;
            if (!DinkConfig.EnableDragDust.Value || _visuals.isMenuAvatar || _currentLevel <= 0 || moveSpeed <= 0.25f)
            {
                emission.rateOverTime = 0f;
                return;
            }

            bool hasGrounded = false;
            Vector3 groundedPos = Vector3.zero;
            for (int i = 1; i < NodeCount; i++)
            {
                if (_groundedFlags[i])
                {
                    hasGrounded = true;
                    groundedPos = _nodes[i];
                    break;
                }
            }

            if (!hasGrounded)
            {
                emission.rateOverTime = 0f;
                return;
            }

            _dragDust.transform.position = groundedPos;
            emission.rateOverTime = Mathf.Clamp(moveSpeed * 6f, 4f, 24f);
        }
    }
}
