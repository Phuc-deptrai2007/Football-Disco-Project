using UnityEngine;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Infrastructure;

namespace DiscoFootball.Presentation
{
    /// <summary>
    /// Quản lý hiệu ứng hình ảnh gợn sóng nhẹ dưới mặt sân qua ObjectPool&lt;PooledVfx&gt;, cài đặt IVfxService (DIP).
    /// </summary>
    public class VfxManager : MonoBehaviour, IVfxService
    {
        public static VfxManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticInstance()
        {
            Instance = null;
        }

        [SerializeField] private PooledVfx screamerTrailPrefab;
        [SerializeField] private PooledVfx collisionWavePrefab;
        [SerializeField] private PooledVfx goalBurstPrefab;

        private ObjectPool<PooledVfx> _skillAuraPool;
        private ObjectPool<PooledVfx> _collisionPool;
        private ObjectPool<PooledVfx> _goalPool;
        private float _lastCollisionRippleTime = -10f;
        private bool _initialized;

        public static VfxManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            var existing = FindAnyObjectByType<VfxManager>();
            if (existing != null)
            {
                Instance = existing;
                existing.InitializePools();
                return existing;
            }

            var go = new GameObject("VfxManager_Auto");
            var mgr = go.AddComponent<VfxManager>();
            Instance = mgr;
            mgr.InitializePools();
            return mgr;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializePools();
        }

        private void OnDestroy()
        {
            ClearAll();
            if (Instance == this) Instance = null;
        }

        private void InitializePools()
        {
            if (_initialized) return;
            _initialized = true;

            Sprite ringSp = ResourceSpriteCatalog.LoadAimRingSprite();
            if (ringSp == null) ringSp = ResourceSpriteCatalog.LoadUISprite("UI_RingBlue");

            if (screamerTrailPrefab == null)
                screamerTrailPrefab = CreateRuntimeTemplate("Tpl_SkillRippleVfx", ringSp, new Color(0.55f, 0.95f, 1f, 0.48f), 0.82f);
            if (collisionWavePrefab == null)
                collisionWavePrefab = CreateRuntimeTemplate("Tpl_TouchRippleVfx", ringSp, new Color(0.95f, 0.98f, 1f, 0.34f), 0.46f);
            if (goalBurstPrefab == null)
                goalBurstPrefab = CreateRuntimeTemplate("Tpl_GoalRingVfx", ringSp, new Color(1f, 0.90f, 0.32f, 0.72f), 1.18f);

            _skillAuraPool = new ObjectPool<PooledVfx>(screamerTrailPrefab, 6, transform);
            _collisionPool = new ObjectPool<PooledVfx>(collisionWavePrefab, 12, transform);
            _goalPool = new ObjectPool<PooledVfx>(goalBurstPrefab, 4, transform);
        }

        private PooledVfx CreateRuntimeTemplate(string name, Sprite sp, Color tint, float worldDiameter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var vfx = go.AddComponent<PooledVfx>();
            float normScale = (sp != null && sp.bounds.size.x > 0.05f) ? (worldDiameter / sp.bounds.size.x) : worldDiameter;
            vfx.ConfigureAppearance(sp, tint, normScale);
            go.SetActive(false);
            return vfx;
        }

        public void SpawnSkillAura(Vector2D worldPos, string skillName)
        {
            InitializePools();
            SpawnFrom(_skillAuraPool, new Vector3(worldPos.X, worldPos.Y, 0.02f), 0.32f);
        }

        public void SpawnCollisionRipple(Vector2D worldPos)
        {
            InitializePools();
            if (Time.unscaledTime - _lastCollisionRippleTime < 0.06f) return;
            _lastCollisionRippleTime = Time.unscaledTime;
            SpawnFrom(_collisionPool, new Vector3(worldPos.X, worldPos.Y, 0.02f), 0.22f);
        }

        public void SpawnGoalCelebration(Vector2D worldPos)
        {
            InitializePools();
            SpawnFrom(_goalPool, new Vector3(worldPos.X, worldPos.Y, -0.02f), 0.70f);
        }

        public void ClearAll()
        {
            _skillAuraPool?.ReleaseAll();
            _collisionPool?.ReleaseAll();
            _goalPool?.ReleaseAll();
        }

        private static void SpawnFrom(ObjectPool<PooledVfx> pool, Vector3 pos, float duration)
        {
            if (pool == null) return;
            PooledVfx vfx = pool.Get(pos, Quaternion.identity);
            vfx.Play(duration, item => pool.Release(item));
        }
    }
}
