using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RepoDink
{
    public class PlayerDinkVisual : MonoBehaviour
    {
        public static readonly List<PlayerDinkVisual> ActiveVisuals = new List<PlayerDinkVisual>();

        private const int NodeCount = 16;

        public PlayerAvatar Avatar => _avatar;
        public bool IsMenuAvatar => _visuals != null && _visuals.isMenuAvatar;

        private PlayerAvatarVisuals _visuals;
        private PlayerAvatar _avatar;
        private GameObject _worldRigRoot;

        private Transform _bodyBottomTransform;
        private Bounds _bodyLocalBounds;
        private bool _hasBodyMeshBounds;
        private Quaternion _bodyToVisualsRotOffset = Quaternion.identity;
        private bool _hasBodyRotOffset;
        private float _bodyResolveTimer;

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
        private Material _shaftTransparentMat;
        private Material _tipTransparentMat;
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
        private Vector3 _lastAppliedOffset;
        private bool _setupDone;

        private DinkSpewEffect _spewEffect;
        private float _spewCooldownTimer;
        private float _spewRemaining;
        private bool _spewTimerInitialized;
        private readonly Dictionary<int, float> _victimDamageTimes = new Dictionary<int, float>();

        public void Setup(PlayerAvatarVisuals visuals)
        {
            if (_setupDone || visuals == null)
            {
                return;
            }

            if (visuals.expressionAvatar)
            {
                Destroy(this);
                return;
            }

            if (visuals.playerAvatarMenu != null &&
                (visuals.playerAvatarMenu.expressionAvatar || visuals.playerAvatarMenu.iconMakerAvatar))
            {
                Destroy(this);
                return;
            }

            _visuals = visuals;
            _avatar = visuals.playerAvatar;

            if (_visuals.isMenuAvatar && !DinkConfig.ShowOnMenuAvatar.Value)
            {
                Destroy(this);
                return;
            }

            TryResolveBodyBottomMesh();

            _worldRigRoot = new GameObject("RepoDink_WorldRig");
            _worldRigRoot.transform.SetParent(null, false);
            if (_visuals.gameObject.scene.IsValid())
            {
                SceneManager.MoveGameObjectToScene(_worldRigRoot, _visuals.gameObject.scene);
            }
            _worldRigRoot.transform.localScale = Vector3.one;

            PlayerDinkCosmeticData settings = DinkCosmeticSync.GetSettingsForPlayer(_avatar, _visuals.isMenuAvatar);
            _lastAppliedOffset = new Vector3(settings.OffsetX, settings.OffsetY, settings.OffsetZ);

            CreateMaterials(settings);
            BuildMeshes();
            BuildDragDust();

            _nodes = new Vector3[NodeCount];
            _prevNodes = new Vector3[NodeCount];
            _groundHeights = new float[NodeCount];
            _groundedFlags = new bool[NodeCount];

            ComputeAnchorFrame(
                settings,
                out Vector3 initialAnchorPos,
                out _,
                out _,
                out Vector3 initialForward,
                out float scaleFactor
            );

            _displayedLength = DinkConfig.BaseLength.Value * scaleFactor;
            _displayedRadius = DinkConfig.BaseRadius.Value * scaleFactor;
            _lastAnchorPos = initialAnchorPos;
            ResetChain(initialAnchorPos, initialForward, _displayedLength);

            if (!ActiveVisuals.Contains(this))
            {
                ActiveVisuals.Add(this);
            }

            _setupDone = true;
            SyncLevelFromStats(animate: false);
            ForceRefreshCosmetics();
        }

        private void OnDestroy()
        {
            ActiveVisuals.Remove(this);

            if (_worldRigRoot != null)
            {
                Destroy(_worldRigRoot);
            }

            if (_shaftMat != null)
            {
                Destroy(_shaftMat);
            }

            if (_tipMat != null)
            {
                Destroy(_tipMat);
            }

            if (_shaftTransparentMat != null)
            {
                Destroy(_shaftTransparentMat);
            }

            if (_tipTransparentMat != null)
            {
                Destroy(_tipTransparentMat);
            }

            if (_dustMat != null)
            {
                Destroy(_dustMat);
            }

            if (_spewEffect != null)
            {
                _spewEffect.Dispose();
                _spewEffect = null;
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

            if (clamped > _currentLevel && _spewTimerInitialized && _spewRemaining <= 0f)
            {
                _spewCooldownTimer = Mathf.Min(_spewCooldownTimer, ComputeRandomSpewInterval(clamped));
            }

            _currentLevel = clamped;
        }

        public void StartSpewFromNetwork(float duration)
        {
            if (!_setupDone || (_visuals != null && _visuals.isMenuAvatar))
            {
                return;
            }

            if (DinkConfig.SpewEnabled != null && !DinkConfig.SpewEnabled.Value)
            {
                return;
            }

            _spewRemaining = Mathf.Max(_spewRemaining, Mathf.Max(0.25f, duration));
            _victimDamageTimes.Clear();
        }

        public void ForceRefreshCosmetics()
        {
            if (!_setupDone)
            {
                return;
            }

            PlayerDinkCosmeticData settings = DinkCosmeticSync.GetSettingsForPlayer(_avatar, _visuals.isMenuAvatar);
            RefreshMaterialColors(settings);
            ApplyOpacityAndMaterials(settings);
        }

        public static void ForceRefreshAllLocalVisuals()
        {
            for (int i = 0; i < ActiveVisuals.Count; i++)
            {
                PlayerDinkVisual visual = ActiveVisuals[i];
                if (visual == null)
                {
                    continue;
                }

                if (visual.IsMenuAvatar || (visual.Avatar != null && visual.Avatar.isLocal))
                {
                    visual.ForceRefreshCosmetics();
                }
            }
        }

        private void TryResolveBodyBottomMesh()
        {
            if (_visuals == null)
            {
                return;
            }

            PlayerCosmetics cosmetics = _visuals.playerCosmetics;
            if (cosmetics != null && cosmetics.cosmeticParents != null)
            {
                for (int i = 0; i < cosmetics.cosmeticParents.Count; i++)
                {
                    PlayerCosmetics.CosmeticParent cp = cosmetics.cosmeticParents[i];
                    if (cp == null || cp.cosmeticType != SemiFunc.CosmeticType.BodyBottomMesh)
                    {
                        continue;
                    }

                    if (TryExtractMeshFromList(cp.baseMeshes) || TryExtractMeshFromList(cp.baseMeshParents))
                    {
                        return;
                    }
                }

                for (int i = 0; i < cosmetics.cosmeticParents.Count; i++)
                {
                    PlayerCosmetics.CosmeticParent cp = cosmetics.cosmeticParents[i];
                    if (cp == null || cp.cosmeticType != SemiFunc.CosmeticType.BodyBottom || cp.parent == null)
                    {
                        continue;
                    }

                    if (TryExtractMeshFromTransform(cp.parent))
                    {
                        return;
                    }
                }
            }

            if (_visuals.meshParent != null)
            {
                MeshFilter[] filters = _visuals.meshParent.GetComponentsInChildren<MeshFilter>(true);
                for (int i = 0; i < filters.Length; i++)
                {
                    MeshFilter mf = filters[i];
                    if (mf == null || mf.sharedMesh == null)
                    {
                        continue;
                    }

                    if (IsBodyBottomName(mf.gameObject.name))
                    {
                        SetResolvedBodyMesh(mf.transform, mf.sharedMesh.bounds);
                        return;
                    }
                }

                SkinnedMeshRenderer[] skinned = _visuals.meshParent.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < skinned.Length; i++)
                {
                    SkinnedMeshRenderer smr = skinned[i];
                    if (smr == null || smr.sharedMesh == null)
                    {
                        continue;
                    }

                    if (IsBodyBottomName(smr.gameObject.name))
                    {
                        SetResolvedBodyMesh(smr.transform, smr.localBounds);
                        return;
                    }
                }
            }
        }

        private bool TryExtractMeshFromList(List<Transform> transforms)
        {
            if (transforms == null)
            {
                return false;
            }

            for (int i = 0; i < transforms.Count; i++)
            {
                if (TryExtractMeshFromTransform(transforms[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryExtractMeshFromTransform(Transform root)
        {
            if (root == null)
            {
                return false;
            }

            MeshFilter mf = root.GetComponent<MeshFilter>() ?? root.GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null)
            {
                SetResolvedBodyMesh(mf.transform, mf.sharedMesh.bounds);
                return true;
            }

            SkinnedMeshRenderer smr = root.GetComponent<SkinnedMeshRenderer>() ?? root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null && smr.sharedMesh != null)
            {
                SetResolvedBodyMesh(smr.transform, smr.localBounds);
                return true;
            }

            return false;
        }

        private void SetResolvedBodyMesh(Transform meshTransform, Bounds localBounds)
        {
            _bodyBottomTransform = meshTransform;
            _bodyLocalBounds = localBounds;
            _hasBodyMeshBounds = true;
            _bodyToVisualsRotOffset = Quaternion.Inverse(meshTransform.rotation) * _visuals.transform.rotation;
            _hasBodyRotOffset = true;
        }

        private static bool IsBodyBottomName(string objName)
        {
            if (string.IsNullOrEmpty(objName))
            {
                return false;
            }

            if (objName.IndexOf("body_bot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                objName.IndexOf("bodybottom", StringComparison.OrdinalIgnoreCase) >= 0 ||
                objName.IndexOf("body bot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                objName.IndexOf("body_lower", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return objName.IndexOf("body", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   objName.IndexOf("top", StringComparison.OrdinalIgnoreCase) < 0 &&
                   objName.IndexOf("head", StringComparison.OrdinalIgnoreCase) < 0 &&
                   objName.IndexOf("arm", StringComparison.OrdinalIgnoreCase) < 0 &&
                   objName.IndexOf("leg", StringComparison.OrdinalIgnoreCase) < 0 &&
                   objName.IndexOf("eye", StringComparison.OrdinalIgnoreCase) < 0 &&
                   objName.IndexOf("grab", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private void ComputeAnchorFrame(
            PlayerDinkCosmeticData settings,
            out Vector3 anchorPos,
            out Vector3 basisRight,
            out Vector3 basisUp,
            out Vector3 basisForward,
            out float scaleFactor)
        {
            scaleFactor = Mathf.Clamp(_visuals.transform.lossyScale.y, 0.25f, 3.0f);

            if (_hasBodyMeshBounds && _bodyBottomTransform != null)
            {
                Quaternion bodyRot = _hasBodyRotOffset
                    ? (_bodyBottomTransform.rotation * _bodyToVisualsRotOffset)
                    : _visuals.transform.rotation;

                basisRight = bodyRot * Vector3.right;
                basisUp = bodyRot * Vector3.up;
                basisForward = bodyRot * Vector3.forward;

                Vector3 worldCenter = _bodyBottomTransform.TransformPoint(_bodyLocalBounds.center);
                Vector3 c = _bodyLocalBounds.center;
                Vector3 e = _bodyLocalBounds.extents;

                float minRight = float.MaxValue;
                float maxRight = float.MinValue;
                float minUp = float.MaxValue;
                float maxUp = float.MinValue;
                float maxForward = float.MinValue;

                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 cornerLocal = c + new Vector3(e.x * sx, e.y * sy, e.z * sz);
                            Vector3 rel = _bodyBottomTransform.TransformPoint(cornerLocal) - worldCenter;

                            float r = Vector3.Dot(rel, basisRight);
                            float u = Vector3.Dot(rel, basisUp);
                            float f = Vector3.Dot(rel, basisForward);

                            if (r < minRight) minRight = r;
                            if (r > maxRight) maxRight = r;
                            if (u < minUp) minUp = u;
                            if (u > maxUp) maxUp = u;
                            if (f > maxForward) maxForward = f;
                        }
                    }
                }

                Vector3 baseAnchor = worldCenter
                    + basisRight * ((minRight + maxRight) * 0.5f)
                    + basisUp * Mathf.Lerp(minUp, maxUp, 0.22f)
                    + basisForward * (maxForward - 0.012f * scaleFactor);

                anchorPos = baseAnchor
                    + basisRight * (settings.OffsetX * scaleFactor)
                    + basisUp * (settings.OffsetY * scaleFactor)
                    + basisForward * (settings.OffsetZ * scaleFactor);
                return;
            }

            basisRight = _visuals.transform.right;
            basisUp = _visuals.transform.up;
            basisForward = _visuals.transform.forward;

            Vector3 fallbackBase = _visuals.transform.position
                + basisUp * (0.34f * scaleFactor)
                + basisForward * (0.16f * scaleFactor);

            anchorPos = fallbackBase
                + basisRight * (settings.OffsetX * scaleFactor)
                + basisUp * (settings.OffsetY * scaleFactor)
                + basisForward * (settings.OffsetZ * scaleFactor);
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

        private void CreateMaterials(PlayerDinkCosmeticData settings)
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

            RefreshMaterialColors(settings);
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
                    if (mr != null && mr.sharedMaterial != _shaftTransparentMat && mr.sharedMaterial != _tipTransparentMat)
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

        private void RefreshMaterialColors(PlayerDinkCosmeticData settings)
        {
            TryUpgradeToBodyMaterial();
            GetConfiguredColors(settings, out Color shaftColor, out Color tipColor);
            ApplyColor(_shaftMat, shaftColor);
            ApplyColor(_tipMat, tipColor);

            if (_shaftTransparentMat != null)
            {
                float alpha = _shaftTransparentMat.HasProperty("_Color")
                    ? _shaftTransparentMat.GetColor("_Color").a
                    : 1f;
                shaftColor.a = alpha;
                ApplyColor(_shaftTransparentMat, shaftColor);
            }

            if (_tipTransparentMat != null)
            {
                float alpha = _tipTransparentMat.HasProperty("_Color")
                    ? _tipTransparentMat.GetColor("_Color").a
                    : 1f;
                tipColor.a = alpha;
                ApplyColor(_tipTransparentMat, tipColor);
            }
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

        private void GetConfiguredColors(PlayerDinkCosmeticData settings, out Color shaftColor, out Color tipColor)
        {
            switch (settings.ColorMode)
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
                    shaftColor = ParseHexOrDefault(settings.ShaftColorHex, new Color(0.91f, 0.70f, 0.60f, 1f));
                    tipColor = ParseHexOrDefault(settings.TipColorHex, new Color(0.85f, 0.53f, 0.53f, 1f));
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
                Color fresnel = Color.Lerp(color, Color.white, 0.25f);
                fresnel.a = color.a;
                mat.SetColor("_FresnelColor", fresnel);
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

        private static Material CreateTransparentMaterial(Color color)
        {
            Shader std = Shader.Find("Standard");
            if (std != null)
            {
                Material mat = new Material(std);
                mat.SetFloat("_Mode", 3f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = 3000;
                ApplyColor(mat, color);
                return mat;
            }

            Shader urp = Shader.Find("Universal Render Pipeline/Lit");
            if (urp != null)
            {
                Material mat = new Material(urp);
                mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
                ApplyColor(mat, color);
                return mat;
            }

            Material fallback = new Material(Shader.Find("Sprites/Default"));
            ApplyColor(fallback, color);
            return fallback;
        }

        private float GetEffectiveOpacity()
        {
            if (_avatar != null && _avatar.isLocal)
            {
                return DinkConfig.VisibleInFirstPerson.Value
                    ? Mathf.Clamp01(DinkConfig.SelfOpacity.Value)
                    : 0f;
            }

            if (_visuals != null && _visuals.isMenuAvatar)
            {
                if (DinkCustomizerUI.PreviewSelfOpacity)
                {
                    return DinkConfig.VisibleInFirstPerson.Value
                        ? Mathf.Clamp01(DinkConfig.SelfOpacity.Value)
                        : 0f;
                }

                return 1f;
            }

            return 1f;
        }

        private void ApplyOpacityAndMaterials(PlayerDinkCosmeticData settings)
        {
            if (_allRenderers == null)
            {
                return;
            }

            float opacity = GetEffectiveOpacity();

            if (opacity <= 0.01f)
            {
                for (int i = 0; i < _allRenderers.Length; i++)
                {
                    if (_allRenderers[i] != null)
                    {
                        _allRenderers[i].enabled = false;
                    }
                }
                return;
            }

            if (opacity < 0.99f)
            {
                GetConfiguredColors(settings, out Color shaftColor, out Color tipColor);
                shaftColor.a = opacity;
                tipColor.a = opacity;

                if (_shaftTransparentMat == null)
                {
                    _shaftTransparentMat = CreateTransparentMaterial(shaftColor);
                }
                else
                {
                    ApplyColor(_shaftTransparentMat, shaftColor);
                }

                if (_tipTransparentMat == null)
                {
                    _tipTransparentMat = CreateTransparentMaterial(tipColor);
                }
                else
                {
                    ApplyColor(_tipTransparentMat, tipColor);
                }

                for (int i = 0; i < _allRenderers.Length; i++)
                {
                    MeshRenderer mr = _allRenderers[i];
                    if (mr == null)
                    {
                        continue;
                    }

                    mr.enabled = true;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.sharedMaterial = mr == _tipRenderer ? _tipTransparentMat : _shaftTransparentMat;
                }
                return;
            }

            for (int i = 0; i < _allRenderers.Length; i++)
            {
                MeshRenderer mr = _allRenderers[i];
                if (mr == null)
                {
                    continue;
                }

                mr.enabled = true;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.sharedMaterial = mr == _tipRenderer ? _tipMat : _shaftMat;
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
            if (!_setupDone || _worldRigRoot == null || _visuals == null)
            {
                return;
            }

            if (!_hasBodyMeshBounds)
            {
                _bodyResolveTimer += Time.deltaTime;
                if (_bodyResolveTimer >= 0.25f)
                {
                    _bodyResolveTimer = 0f;
                    TryResolveBodyBottomMesh();
                }
            }

            if (!_visuals.isMenuAvatar)
            {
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
            }

            PlayerDinkCosmeticData settings = DinkCosmeticSync.GetSettingsForPlayer(_avatar, _visuals.isMenuAvatar);

            _colorRefreshTimer += Time.deltaTime;
            if (_colorRefreshTimer >= 0.25f)
            {
                _colorRefreshTimer = 0f;
                RefreshMaterialColors(settings);
                ApplyOpacityAndMaterials(settings);
            }

            bool shouldHide = (_visuals.meshParent != null && !_visuals.meshParent.activeInHierarchy) ||
                              (_avatar != null && (_avatar.isDisabled || _avatar.deadSet));

            if (shouldHide)
            {
                _spewRemaining = 0f;
                if (_spewEffect != null)
                {
                    Vector3 lastTip = _tipMesh != null ? _tipMesh.position : transform.position;
                    _spewEffect.Tick(false, lastTip, Quaternion.identity);
                }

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

            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            if (dt <= 0.0001f)
            {
                return;
            }

            ComputeAnchorFrame(
                settings,
                out Vector3 anchorPos,
                out Vector3 basisRight,
                out Vector3 basisUp,
                out Vector3 basisForward,
                out float scaleFactor
            );

            Vector3 currentOffset = new Vector3(settings.OffsetX, settings.OffsetY, settings.OffsetZ);
            if ((currentOffset - _lastAppliedOffset).sqrMagnitude > 0.000001f)
            {
                Vector3 deltaOffset = currentOffset - _lastAppliedOffset;
                Vector3 deltaWorld = (basisRight * deltaOffset.x + basisUp * deltaOffset.y + basisForward * deltaOffset.z) * scaleFactor;
                for (int i = 0; i < NodeCount; i++)
                {
                    _nodes[i] += deltaWorld;
                    _prevNodes[i] += deltaWorld;
                }
                _lastAppliedOffset = currentOffset;
            }

            int effectiveLevel = _visuals.isMenuAvatar ? DinkCustomizerUI.PreviewLevel : _currentLevel;

            float targetLength = Mathf.Min(
                DinkConfig.MaxVisualLength.Value,
                DinkConfig.BaseLength.Value + effectiveLevel * DinkConfig.LengthPerUpgrade.Value
            ) * scaleFactor;
            float targetRadius = Mathf.Min(
                DinkConfig.BaseRadius.Value * 3f,
                DinkConfig.BaseRadius.Value + effectiveLevel * DinkConfig.RadiusPerUpgrade.Value
            ) * scaleFactor;

            _displayedLength = Mathf.Lerp(_displayedLength, targetLength, dt * 7f);
            _displayedRadius = Mathf.Lerp(_displayedRadius, targetRadius, dt * 7f);

            float renderRadius = _displayedRadius;
            if (_popTimer > 0f)
            {
                _popTimer = Mathf.Max(0f, _popTimer - dt);
                float pop = Mathf.Sin((_popTimer / 0.45f) * Mathf.PI) * 0.25f;
                renderRadius *= 1f + pop;
            }

            bool isSpewing = UpdateSpewState(dt, effectiveLevel);

            SimulateVerletChain(
                dt,
                anchorPos,
                basisForward,
                scaleFactor,
                effectiveLevel,
                _displayedLength,
                renderRadius,
                isSpewing
            );
            UpdateVisualTransforms(anchorPos, basisRight, basisUp, basisForward, renderRadius);
            UpdateDragDust(dt, anchorPos, effectiveLevel);
            UpdateSpewVisualAndDamage(isSpewing, basisForward);
        }

        private bool UpdateSpewState(float dt, int effectiveLevel)
        {
            if (_visuals.isMenuAvatar || _avatar == null)
            {
                _spewRemaining = 0f;
                return false;
            }

            bool spewEnabled = DinkConfig.SpewEnabled == null || DinkConfig.SpewEnabled.Value;
            bool inGameplay = SemiFunc.RunIsLevel() || SemiFunc.RunIsShop() || SemiFunc.RunIsArena();
            if (!spewEnabled || !inGameplay)
            {
                _spewRemaining = 0f;
                return false;
            }

            if (_avatar.isLocal)
            {
                if (!_spewTimerInitialized)
                {
                    ResetSpewTimer(effectiveLevel);
                }

                if (_spewRemaining > 0f)
                {
                    _spewRemaining = Mathf.Max(0f, _spewRemaining - dt);
                    if (_spewRemaining <= 0f)
                    {
                        ResetSpewTimer(effectiveLevel);
                    }
                }
                else
                {
                    _spewCooldownTimer -= dt;
                    if (_spewCooldownTimer <= 0f)
                    {
                        float dur = DinkConfig.SpewDuration != null ? DinkConfig.SpewDuration.Value : 2.0f;
                        _spewRemaining = Mathf.Max(0.25f, dur);
                        _victimDamageTimes.Clear();
                        DinkSpewSync.BroadcastSpew(_avatar.steamID, _spewRemaining);
                    }
                }
            }
            else if (_spewRemaining > 0f)
            {
                _spewRemaining = Mathf.Max(0f, _spewRemaining - dt);
            }

            return _spewRemaining > 0f;
        }

        private void ResetSpewTimer(int level)
        {
            _spewCooldownTimer = ComputeRandomSpewInterval(level);
            _spewTimerInitialized = true;
        }

        private static float ComputeRandomSpewInterval(int level)
        {
            float baseMin = DinkConfig.SpewBaseMinInterval != null ? DinkConfig.SpewBaseMinInterval.Value : 35f;
            float baseMax = DinkConfig.SpewBaseMaxInterval != null ? DinkConfig.SpewBaseMaxInterval.Value : 75f;
            if (baseMax < baseMin)
            {
                float tmp = baseMin;
                baseMin = baseMax;
                baseMax = tmp;
            }

            float mult = DinkConfig.SpewIntervalMultiplierPerUpgrade != null
                ? DinkConfig.SpewIntervalMultiplierPerUpgrade.Value
                : 0.78f;
            float floor = DinkConfig.SpewMinIntervalFloor != null ? DinkConfig.SpewMinIntervalFloor.Value : 4f;

            float scale = Mathf.Pow(Mathf.Clamp(mult, 0.1f, 1f), Mathf.Max(0, level));
            float minInt = Mathf.Max(floor, baseMin * scale);
            float maxInt = Mathf.Max(minInt + 0.5f, baseMax * scale);
            return UnityEngine.Random.Range(minInt, maxInt);
        }

        private void UpdateSpewVisualAndDamage(bool isSpewing, Vector3 basisForward)
        {
            Vector3 tipPos = _tipMesh != null ? _tipMesh.position : _nodes[NodeCount - 1];
            Vector3 tipTangent = _nodes[NodeCount - 1] - _nodes[NodeCount - 2];
            if (tipTangent.sqrMagnitude < 0.0001f)
            {
                tipTangent = basisForward;
            }

            tipTangent.Normalize();
            Vector3 spewDir = Vector3.Slerp(tipTangent, basisForward, 0.45f).normalized;
            if (spewDir.y < -0.25f)
            {
                Vector3 levelForward = new Vector3(spewDir.x, -0.15f, spewDir.z);
                if (levelForward.sqrMagnitude > 0.0001f)
                {
                    spewDir = Vector3.Slerp(spewDir, levelForward.normalized, 0.55f).normalized;
                }
            }

            Quaternion aimRot = spewDir.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(spewDir, Vector3.up)
                : Quaternion.identity;

            if (_spewEffect == null && isSpewing)
            {
                _spewEffect = new DinkSpewEffect(gameObject.scene);
            }

            if (_spewEffect != null)
            {
                _spewEffect.Tick(isSpewing, tipPos, aimRot);
            }

            if (isSpewing && _avatar != null && _avatar.isLocal && !_visuals.isMenuAvatar)
            {
                ApplySpewDamage(tipPos, spewDir);
            }
        }

        private void ApplySpewDamage(Vector3 tipPos, Vector3 spewDir)
        {
            List<PlayerAvatar> players = SemiFunc.PlayerGetAll();
            if (players == null || players.Count == 0)
            {
                return;
            }

            float range = DinkConfig.SpewRange != null ? DinkConfig.SpewRange.Value : 4.5f;
            int damage = DinkConfig.SpewDamage != null ? Mathf.Max(1, DinkConfig.SpewDamage.Value) : 8;
            float cooldown = DinkConfig.SpewDamageCooldown != null ? DinkConfig.SpewDamageCooldown.Value : 0.45f;
            bool hurtSelf = DinkConfig.SpewHurtsSelf != null && DinkConfig.SpewHurtsSelf.Value;
            LayerMask visionMask = SemiFunc.LayerMaskGetVisionObstruct();

            for (int i = 0; i < players.Count; i++)
            {
                PlayerAvatar target = players[i];
                if (target == null || target.deadSet || target.isDisabled || target.playerHealth == null)
                {
                    continue;
                }

                if (target == _avatar && !hurtSelf)
                {
                    continue;
                }

                int victimId = target.GetInstanceID();
                if (_victimDamageTimes.TryGetValue(victimId, out float lastHitTime) &&
                    Time.time - lastHitTime < cooldown)
                {
                    continue;
                }

                Vector3 torsoBottom = target.transform.position + Vector3.up * 0.15f;
                Vector3 torsoTop = target.transform.position + Vector3.up * 1.15f;
                Vector3 chestCenter = (torsoBottom + torsoTop) * 0.5f;

                float minDistSq = float.MaxValue;
                const int Samples = 6;
                for (int s = 1; s <= Samples; s++)
                {
                    float t = (float)s / Samples;
                    Vector3 samplePos = tipPos + spewDir * (range * t) + Vector3.down * (0.45f * t * t * range);
                    Vector3 closest = ClosestPointOnSegment(torsoBottom, torsoTop, samplePos);
                    float distSq = (samplePos - closest).sqrMagnitude;
                    if (distSq < minDistSq)
                    {
                        minDistSq = distSq;
                    }
                }

                if (minDistSq > 0.58f * 0.58f)
                {
                    continue;
                }

                if (visionMask.value != 0 &&
                    Physics.Linecast(tipPos, chestCenter, visionMask, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                _victimDamageTimes[victimId] = Time.time;
                if (target.isLocal)
                {
                    target.playerHealth.Hurt(damage, true, -1, false);
                }
                else
                {
                    target.playerHealth.HurtOther(damage, tipPos, true, -1, false);
                }

                target.ForceImpulse(spewDir * 3.5f + Vector3.up * 1.2f);
            }
        }

        private static Vector3 ClosestPointOnSegment(Vector3 a, Vector3 b, Vector3 point)
        {
            Vector3 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq <= 0.00001f)
            {
                return a;
            }

            float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / lenSq);
            return a + ab * t;
        }

        private void SimulateVerletChain(
            float dt,
            Vector3 anchorPos,
            Vector3 anchorForward,
            float scaleFactor,
            int effectiveLevel,
            float totalLength,
            float radius,
            bool isSpewing)
        {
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

            float fallbackFloorY;
            if (_visuals.isMenuAvatar)
            {
                fallbackFloorY = effectiveLevel > 0
                    ? anchorPos.y - 0.34f * scaleFactor
                    : anchorPos.y - 1.5f * scaleFactor;
            }
            else
            {
                fallbackFloorY = _avatar != null ? _avatar.transform.position.y : anchorPos.y - 0.35f * scaleFactor;
            }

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
                bool grounded = (!_visuals.isMenuAvatar || effectiveLevel > 0) && _nodes[i].y <= groundY + radius + 0.025f;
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

                if (isSpewing && i >= NodeCount / 2)
                {
                    float tipWeight = (float)(i - NodeCount / 2) / (NodeCount - 1 - NodeCount / 2);
                    Vector3 lateral = Vector3.Cross(Vector3.up, anchorForward);
                    if (lateral.sqrMagnitude > 0.0001f)
                    {
                        lateral.Normalize();
                    }

                    float whipWave = Mathf.Sin(Time.time * 24f + i * 0.85f) * 2.2f;
                    accel += (Vector3.up * 6.5f + anchorForward * 5.0f + lateral * whipWave) * tipWeight;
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

                    if (!_visuals.isMenuAvatar || effectiveLevel > 0)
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

        private void UpdateVisualTransforms(
            Vector3 anchorPos,
            Vector3 anchorRight,
            Vector3 anchorUp,
            Vector3 anchorForward,
            float radius)
        {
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

        private void UpdateDragDust(float dt, Vector3 anchorPos, int effectiveLevel)
        {
            float moveSpeed = (anchorPos - _lastAnchorPos).magnitude / Mathf.Max(dt, 0.001f);
            _lastAnchorPos = anchorPos;

            if (_dragDust == null)
            {
                return;
            }

            ParticleSystem.EmissionModule emission = _dragDust.emission;
            float opacity = GetEffectiveOpacity();
            if (!DinkConfig.EnableDragDust.Value || _visuals.isMenuAvatar || effectiveLevel <= 0 || opacity <= 0.01f || moveSpeed <= 0.25f)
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
