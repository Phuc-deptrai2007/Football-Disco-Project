using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiscoFootball.Infrastructure
{
    public class ObjectPool<T> where T : Component
    {
        private readonly T _prefab;
        private readonly Transform _parent;
        private readonly Stack<T> _inactive = new Stack<T>();
        private readonly List<T> _active = new List<T>();

        public ObjectPool(T prefab, int initialSize = 8, Transform parent = null)
        {
            _prefab = prefab ?? throw new ArgumentNullException(nameof(prefab));
            _parent = parent;

            for (int i = 0; i < initialSize; i++)
            {
                T obj = UnityEngine.Object.Instantiate(_prefab, _parent);
                obj.gameObject.SetActive(false);
                _inactive.Push(obj);
            }
        }

        public T Get(Vector3 position, Quaternion rotation)
        {
            T item = _inactive.Count > 0
                ? _inactive.Pop()
                : UnityEngine.Object.Instantiate(_prefab, _parent);

            item.transform.SetPositionAndRotation(position, rotation);
            item.gameObject.SetActive(true);
            _active.Add(item);
            return item;
        }

        public void Release(T item)
        {
            if (item == null || !_active.Remove(item)) return;
            item.gameObject.SetActive(false);
            _inactive.Push(item);
        }

        public void ReleaseAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                T item = _active[i];
                if (item != null)
                {
                    item.gameObject.SetActive(false);
                    _inactive.Push(item);
                }
            }
            _active.Clear();
        }
    }
}
