using System;
using System.Collections.Generic;
using UnityEngine;

namespace Joak.Core
{
    public interface IPoolable
    {
        void OnSpawned();
        void OnDespawned();
    }

    /// <summary>Havuzdaki bir örneğin kimlik kaydı.</summary>
    public sealed class PooledObject : MonoBehaviour
    {
        internal string Key;
        internal bool Active;
        internal int Generation;
    }

    /// <summary>
    /// Mermi, kovan, iz ve partikül havuzu. Üst sınıra ulaşan havuz en eski
    /// örneği geri dönüştürür; böylece çatışmada bellek büyümez.
    /// </summary>
    public sealed class PoolManager : MonoBehaviour
    {
        private sealed class Pool
        {
            public Func<GameObject> factory;
            public int maxActive;
            public Transform root;
            public readonly Stack<PooledObject> idle = new Stack<PooledObject>();
            public readonly LinkedList<PooledObject> active = new LinkedList<PooledObject>();
        }

        private struct DelayedRelease
        {
            public PooledObject target;
            public int generation;
            public float time;
        }

        public static PoolManager Instance { get; private set; }

        private readonly Dictionary<string, Pool> pools = new Dictionary<string, Pool>();
        private readonly List<DelayedRelease> delayed = new List<DelayedRelease>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool IsRegistered(string key) => key != null && pools.ContainsKey(key);

        public void Register(string key, Func<GameObject> factory, int prewarm = 0, int maxActive = 128)
        {
            if (string.IsNullOrEmpty(key) || factory == null || pools.ContainsKey(key)) return;

            var root = new GameObject("Pool_" + key).transform;
            root.SetParent(transform, false);
            var pool = new Pool { factory = factory, maxActive = Mathf.Max(1, maxActive), root = root };
            pools.Add(key, pool);

            for (int i = 0; i < Mathf.Min(prewarm, pool.maxActive); i++)
            {
                PooledObject item = Create(key, pool);
                if (item != null) pool.idle.Push(item);
            }
        }

        public void RegisterPrefab(GameObject prefab, int prewarm = 0, int maxActive = 128)
        {
            if (prefab == null) return;
            Register(prefab.name, () => Instantiate(prefab), prewarm, maxActive);
        }

        private static PooledObject Create(string key, Pool pool)
        {
            GameObject instance = pool.factory();
            if (instance == null) return null;

            instance.SetActive(false);
            instance.transform.SetParent(pool.root, false);
            if (!instance.TryGetComponent(out PooledObject item)) item = instance.AddComponent<PooledObject>();
            item.Key = key;
            return item;
        }

        public GameObject Spawn(string key, Vector3 position, Quaternion rotation, float lifetime = 0f)
        {
            if (key == null || !pools.TryGetValue(key, out Pool pool))
            {
                Debug.LogWarning($"[Pool] Kayıtlı değil: {key}");
                return null;
            }

            PooledObject item = null;
            while (item == null && pool.idle.Count > 0) item = pool.idle.Pop();

            if (item == null && pool.active.Count >= pool.maxActive)
            {
                while (pool.active.First != null && pool.active.First.Value == null) pool.active.RemoveFirst();
                if (pool.active.First != null)
                {
                    PooledObject oldest = pool.active.First.Value;
                    Release(oldest.gameObject);
                    if (pool.idle.Count > 0) item = pool.idle.Pop();
                }
            }

            if (item == null) item = Create(key, pool);
            if (item == null) return null;

            item.Active = true;
            item.Generation++;
            pool.active.AddLast(item);

            Transform t = item.transform;
            t.SetPositionAndRotation(position, rotation);
            item.gameObject.SetActive(true);
            foreach (var poolable in item.GetComponents<IPoolable>()) poolable.OnSpawned();

            if (lifetime > 0f)
                delayed.Add(new DelayedRelease { target = item, generation = item.Generation, time = Time.time + lifetime });

            return item.gameObject;
        }

        public void Release(GameObject instance)
        {
            if (instance == null) return;

            if (!instance.TryGetComponent(out PooledObject item) || item.Key == null
                || !pools.TryGetValue(item.Key, out Pool pool))
            {
                Destroy(instance);
                return;
            }

            if (!item.Active) return;
            item.Active = false;
            pool.active.Remove(item);
            foreach (var poolable in item.GetComponents<IPoolable>()) poolable.OnDespawned();
            instance.SetActive(false);
            instance.transform.SetParent(pool.root, false);
            pool.idle.Push(item);
        }

        private void Update()
        {
            float now = Time.time;
            for (int i = delayed.Count - 1; i >= 0; i--)
            {
                DelayedRelease entry = delayed[i];
                if (entry.target != null && now < entry.time) continue;

                delayed[i] = delayed[delayed.Count - 1];
                delayed.RemoveAt(delayed.Count - 1);
                if (entry.target != null && entry.target.Generation == entry.generation)
                    Release(entry.target.gameObject);
            }
        }
    }
}
