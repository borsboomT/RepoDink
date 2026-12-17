using System;
using System.Collections.Generic;
using REPOLib.Modules;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RepoDink
{
    public sealed class DinkSpewEffect
    {
        private static readonly Color CreamyWhite = new Color(0.97f, 0.97f, 1.0f, 1.0f);
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropTintColor = Shader.PropertyToID("_TintColor");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

        private readonly Scene _targetScene;
        private readonly List<Material> _clonedMaterials = new List<Material>();
        private readonly List<ParticleSystem> _fallbackSystems = new List<ParticleSystem>();

        private GameObject _root;
        private SemiPuke _semiPuke;
        private bool _usingFallback;
        private bool _initialized;
        private bool _wasActive;

        public DinkSpewEffect(Scene targetScene)
        {
            _targetScene = targetScene;
        }

        public void Tick(bool active, Vector3 tipPos, Quaternion aimRot)
        {
            if (!_initialized)
            {
                if (!active)
                {
                    return;
                }

                Initialize();
            }
            else if (_usingFallback && active && !_wasActive)
            {
                // If an EnemySlowMouth template loaded later in the scene, upgrade from fallback.
                SemiPuke lateTemplate = FindSemiPukeTemplate();
                if (lateTemplate != null)
                {
                    Dispose();
                    Initialize();
                }
            }

            if (_root == null)
            {
                _wasActive = false;
                return;
            }

            if (!_usingFallback && _semiPuke != null)
            {
                if (active)
                {
                    if (!_root.activeSelf)
                    {
                        _root.SetActive(true);
                    }

                    _root.transform.SetPositionAndRotation(tipPos, aimRot);
                    _semiPuke.PukeActive(tipPos, aimRot);
                }
                else if (_wasActive)
                {
                    // Let SemiPuke naturally transition out of active spew when PukeActive stops being called.
                    _root.transform.SetPositionAndRotation(tipPos, aimRot);
                }
            }
            else
            {
                _root.transform.SetPositionAndRotation(tipPos, aimRot);
                for (int i = 0; i < _fallbackSystems.Count; i++)
                {
                    ParticleSystem ps = _fallbackSystems[i];
                    if (ps == null)
                    {
                        continue;
                    }

                    if (active)
                    {
                        if (!ps.isPlaying)
                        {
                            ps.Play(true);
                        }
                    }
                    else if (ps.isPlaying)
                    {
                        ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }
                }
            }

            _wasActive = active;
        }

        public void Dispose()
        {
            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root);
                _root = null;
            }

            _semiPuke = null;
            _fallbackSystems.Clear();

            for (int i = 0; i < _clonedMaterials.Count; i++)
            {
                if (_clonedMaterials[i] != null)
                {
                    UnityEngine.Object.Destroy(_clonedMaterials[i]);
                }
            }

            _clonedMaterials.Clear();
            _initialized = false;
            _usingFallback = false;
            _wasActive = false;
        }

        private void Initialize()
        {
            _initialized = true;

            SemiPuke template = FindSemiPukeTemplate();
            if (template != null)
            {
                _usingFallback = false;
                _root = UnityEngine.Object.Instantiate(template.gameObject);
                _root.name = "RepoDink_WhiteSpew";
                MoveToTargetScene(_root);

                _semiPuke = _root.GetComponent<SemiPuke>();
                if (_semiPuke == null)
                {
                    _semiPuke = _root.GetComponentInChildren<SemiPuke>(true);
                }

                SanitizeAndRecolorClone(_root, _semiPuke);
                _root.SetActive(true);
                return;
            }

            _usingFallback = true;
            CreateProceduralFallback();
        }

        private void MoveToTargetScene(GameObject go)
        {
            if (go == null)
            {
                return;
            }

            if (_targetScene.IsValid() && _targetScene.isLoaded && go.transform.parent == null)
            {
                SceneManager.MoveGameObjectToScene(go, _targetScene);
            }
        }

        private void SanitizeAndRecolorClone(GameObject root, SemiPuke semiPuke)
        {
            if (root == null)
            {
                return;
            }

            // Disable built-in HurtColliders so our authoritative local hit detection handles player-only damage.
            HurtCollider[] hurtColliders = root.GetComponentsInChildren<HurtCollider>(true);
            for (int i = 0; i < hurtColliders.Length; i++)
            {
                HurtCollider hc = hurtColliders[i];
                if (hc != null)
                {
                    hc.enabled = false;
                    hc.gameObject.SetActive(false);
                }
            }

            EnemySlowMouthParticlePukeCollision[] collisions =
                root.GetComponentsInChildren<EnemySlowMouthParticlePukeCollision>(true);
            for (int i = 0; i < collisions.Length; i++)
            {
                EnemySlowMouthParticlePukeCollision col = collisions[i];
                if (col == null)
                {
                    continue;
                }

                if (col.hurtCollider != null)
                {
                    col.hurtCollider.SetActive(false);
                }

                col.pukeBubbleParticles = CloneExternalParticleIfNeeded(col.pukeBubbleParticles, root.transform);
                col.pukeSplashParticles = CloneExternalParticleIfNeeded(col.pukeSplashParticles, root.transform);
                col.pukeSmokeParticles = CloneExternalParticleIfNeeded(col.pukeSmokeParticles, root.transform);
            }

            if (semiPuke != null)
            {
                semiPuke.pukeEnd = CloneExternalParticleIfNeeded(semiPuke.pukeEnd, root.transform);

                if (semiPuke.pukeParticles != null)
                {
                    for (int i = 0; i < semiPuke.pukeParticles.Count; i++)
                    {
                        semiPuke.pukeParticles[i] = CloneExternalParticleIfNeeded(semiPuke.pukeParticles[i], root.transform);
                    }
                }

                if (semiPuke.baseParticles != null)
                {
                    for (int i = 0; i < semiPuke.baseParticles.Count; i++)
                    {
                        semiPuke.baseParticles[i] = CloneExternalParticleIfNeeded(semiPuke.baseParticles[i], root.transform);
                    }
                }
            }

            ParticleSystem[] particleSystems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < particleSystems.Length; i++)
            {
                RecolorParticleSystemToWhite(particleSystems[i]);
            }

            Light[] lights = root.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null)
                {
                    lights[i].color = CreamyWhite;
                }
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                RecolorRendererMaterialsToWhite(renderers[i]);
            }
        }

        private ParticleSystem CloneExternalParticleIfNeeded(ParticleSystem ps, Transform newParent)
        {
            if (ps == null || ps.transform.IsChildOf(newParent))
            {
                return ps;
            }

            GameObject clone = UnityEngine.Object.Instantiate(ps.gameObject, newParent);
            clone.name = ps.gameObject.name + "_RepoDinkClone";
            return clone.GetComponent<ParticleSystem>();
        }

        private void RecolorRendererMaterialsToWhite(Renderer renderer)
        {
            if (renderer == null)
            {
                return;
            }

            Material[] shared = renderer.sharedMaterials;
            if (shared == null || shared.Length == 0)
            {
                return;
            }

            bool changed = false;
            Material[] cloned = new Material[shared.Length];
            for (int i = 0; i < shared.Length; i++)
            {
                Material src = shared[i];
                if (src == null)
                {
                    continue;
                }

                Material copy = new Material(src);
                _clonedMaterials.Add(copy);
                TintMaterialWhite(copy);
                cloned[i] = copy;
                changed = true;
            }

            if (changed)
            {
                renderer.sharedMaterials = cloned;
            }
        }

        private static void TintMaterialWhite(Material mat)
        {
            if (mat == null)
            {
                return;
            }

            if (mat.HasProperty(PropColor))
            {
                Color c = mat.GetColor(PropColor);
                mat.SetColor(PropColor, new Color(CreamyWhite.r, CreamyWhite.g, CreamyWhite.b, c.a));
            }

            if (mat.HasProperty(PropBaseColor))
            {
                Color c = mat.GetColor(PropBaseColor);
                mat.SetColor(PropBaseColor, new Color(CreamyWhite.r, CreamyWhite.g, CreamyWhite.b, c.a));
            }

            if (mat.HasProperty(PropTintColor))
            {
                Color c = mat.GetColor(PropTintColor);
                mat.SetColor(PropTintColor, new Color(CreamyWhite.r, CreamyWhite.g, CreamyWhite.b, c.a));
            }

            if (mat.HasProperty(PropEmissionColor))
            {
                Color e = mat.GetColor(PropEmissionColor);
                float maxChannel = Mathf.Max(e.r, Mathf.Max(e.g, e.b));
                if (maxChannel > 0.001f)
                {
                    mat.SetColor(
                        PropEmissionColor,
                        new Color(CreamyWhite.r * maxChannel, CreamyWhite.g * maxChannel, CreamyWhite.b * maxChannel, e.a)
                    );
                }
            }
        }

        private static void RecolorParticleSystemToWhite(ParticleSystem ps)
        {
            if (ps == null)
            {
                return;
            }

            ParticleSystem.MainModule main = ps.main;
            main.startColor = RecolorMinMaxGradient(main.startColor);

            ParticleSystem.ColorOverLifetimeModule colOverLife = ps.colorOverLifetime;
            if (colOverLife.enabled)
            {
                colOverLife.color = RecolorMinMaxGradient(colOverLife.color);
            }

            ParticleSystem.ColorBySpeedModule colBySpeed = ps.colorBySpeed;
            if (colBySpeed.enabled)
            {
                colBySpeed.color = RecolorMinMaxGradient(colBySpeed.color);
            }

            ParticleSystem.TrailModule trails = ps.trails;
            if (trails.enabled)
            {
                trails.colorOverLifetime = RecolorMinMaxGradient(trails.colorOverLifetime);
                trails.colorOverTrail = RecolorMinMaxGradient(trails.colorOverTrail);
            }
        }

        private static ParticleSystem.MinMaxGradient RecolorMinMaxGradient(ParticleSystem.MinMaxGradient src)
        {
            switch (src.mode)
            {
                case ParticleSystemGradientMode.Color:
                    return new ParticleSystem.MinMaxGradient(
                        new Color(CreamyWhite.r, CreamyWhite.g, CreamyWhite.b, src.color.a)
                    );

                case ParticleSystemGradientMode.TwoColors:
                    return new ParticleSystem.MinMaxGradient(
                        new Color(CreamyWhite.r, CreamyWhite.g, CreamyWhite.b, src.colorMin.a),
                        new Color(CreamyWhite.r, CreamyWhite.g, CreamyWhite.b, src.colorMax.a)
                    );

                case ParticleSystemGradientMode.Gradient:
                    return new ParticleSystem.MinMaxGradient(RecolorGradient(src.gradient));

                case ParticleSystemGradientMode.TwoGradients:
                    return new ParticleSystem.MinMaxGradient(
                        RecolorGradient(src.gradientMin),
                        RecolorGradient(src.gradientMax)
                    );

                default:
                    return new ParticleSystem.MinMaxGradient(CreamyWhite);
            }
        }

        private static Gradient RecolorGradient(Gradient src)
        {
            Gradient g = new Gradient();
            if (src == null)
            {
                g.SetKeys(
                    new[]
                    {
                        new GradientColorKey(CreamyWhite, 0f),
                        new GradientColorKey(CreamyWhite, 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(1f, 0f),
                        new GradientAlphaKey(0f, 1f)
                    }
                );
                return g;
            }

            GradientColorKey[] colorKeys = new GradientColorKey[2]
            {
                new GradientColorKey(CreamyWhite, 0f),
                new GradientColorKey(CreamyWhite, 1f)
            };

            GradientAlphaKey[] alphaKeys = src.alphaKeys;
            if (alphaKeys == null || alphaKeys.Length == 0)
            {
                alphaKeys = new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0f, 1f)
                };
            }

            g.SetKeys(colorKeys, alphaKeys);
            return g;
        }

        private void CreateProceduralFallback()
        {
            _root = new GameObject("RepoDink_WhiteSpewFallback");
            MoveToTargetScene(_root);

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Particles/Standard Unlit");
            }

            Material mat = shader != null ? new Material(shader) : null;
            if (mat != null)
            {
                mat.color = CreamyWhite;
                _clonedMaterials.Add(mat);
            }

            ParticleSystem streamPs = _root.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = streamPs.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 1.0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.12f);
            main.gravityModifier = 1.15f;
            main.startColor = CreamyWhite;
            main.maxParticles = 240;

            ParticleSystem.EmissionModule emission = streamPs.emission;
            emission.rateOverTime = 70f;

            ParticleSystem.ShapeModule shape = streamPs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.018f;

            ParticleSystem.ColorOverLifetimeModule col = streamPs.colorOverLifetime;
            col.enabled = true;
            col.color = RecolorMinMaxGradient(new ParticleSystem.MinMaxGradient(RecolorGradient(null)));

            ParticleSystemRenderer renderer = _root.GetComponent<ParticleSystemRenderer>();
            if (renderer != null && mat != null)
            {
                renderer.sharedMaterial = mat;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
            }

            _fallbackSystems.Add(streamPs);
        }

        private static SemiPuke FindSemiPukeTemplate()
        {
            try
            {
                if (EnemyDirector.instance != null)
                {
                    SemiPuke fromDir =
                        FindFromSetupList(EnemyDirector.instance.enemiesDifficulty1) ??
                        FindFromSetupList(EnemyDirector.instance.enemiesDifficulty2) ??
                        FindFromSetupList(EnemyDirector.instance.enemiesDifficulty3);
                    if (fromDir != null)
                    {
                        return fromDir;
                    }
                }
            }
            catch (Exception)
            {
            }

            try
            {
                IReadOnlyList<EnemySetup> allEnemies = Enemies.AllEnemies;
                if (allEnemies != null)
                {
                    for (int i = 0; i < allEnemies.Count; i++)
                    {
                        SemiPuke found = FindFromSetup(allEnemies[i]);
                        if (found != null)
                        {
                            return found;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }

            try
            {
                EnemySlowMouth[] slowMouths = Resources.FindObjectsOfTypeAll<EnemySlowMouth>();
                if (slowMouths != null)
                {
                    for (int i = 0; i < slowMouths.Length; i++)
                    {
                        if (slowMouths[i] != null && slowMouths[i].semiPuke != null)
                        {
                            return slowMouths[i].semiPuke;
                        }
                    }
                }

                SemiPuke[] pukes = Resources.FindObjectsOfTypeAll<SemiPuke>();
                if (pukes != null)
                {
                    for (int i = 0; i < pukes.Length; i++)
                    {
                        if (pukes[i] != null)
                        {
                            return pukes[i];
                        }
                    }
                }
            }
            catch (Exception)
            {
            }

            return null;
        }

        private static SemiPuke FindFromSetupList(List<EnemySetup> setups)
        {
            if (setups == null)
            {
                return null;
            }

            for (int i = 0; i < setups.Count; i++)
            {
                SemiPuke found = FindFromSetup(setups[i]);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static SemiPuke FindFromSetup(EnemySetup setup)
        {
            if (setup == null || setup.spawnObjects == null)
            {
                return null;
            }

            for (int i = 0; i < setup.spawnObjects.Count; i++)
            {
                PrefabRef prefabRef = setup.spawnObjects[i];
                if (prefabRef == null || prefabRef.Prefab == null)
                {
                    continue;
                }

                GameObject prefab = prefabRef.Prefab;
                EnemySlowMouth slowMouth = prefab.GetComponentInChildren<EnemySlowMouth>(true);
                if (slowMouth != null && slowMouth.semiPuke != null)
                {
                    return slowMouth.semiPuke;
                }

                SemiPuke puke = prefab.GetComponentInChildren<SemiPuke>(true);
                if (puke != null)
                {
                    return puke;
                }
            }

            return null;
        }
    }
}
