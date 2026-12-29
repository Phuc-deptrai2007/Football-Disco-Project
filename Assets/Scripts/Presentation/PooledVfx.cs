using System;
using UnityEngine;

namespace DiscoFootball.Presentation
{
    public class PooledVfx : MonoBehaviour
    {
        private float _duration;
        private float _timer;
        private Vector3 _baseScale;
        private SpriteRenderer _sr;
        private Color _baseColor = Color.white;
        private Action<PooledVfx> _onFinished;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            if (_sr != null) _baseColor = _sr.color;
            _baseScale = transform.localScale.sqrMagnitude > 0.01f ? transform.localScale : Vector3.one;
        }

        public void ConfigureAppearance(Sprite sprite, Color tint, float startScale)
        {
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) _sr = gameObject.AddComponent<SpriteRenderer>();
            if (sprite != null) _sr.sprite = sprite;
            _sr.color = tint;
            _sr.sortingOrder = 10;
            _baseColor = tint;
            _baseScale = new Vector3(startScale, startScale, 1f);
            transform.localScale = _baseScale;
        }

        public void Play(float duration, Action<PooledVfx> onFinished)
        {
            _duration = Mathf.Max(0.05f, duration);
            _timer = _duration;
            _onFinished = onFinished;
            transform.localScale = _baseScale * 0.65f;
            if (_sr != null) _sr.color = _baseColor;
        }

        private void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            float progress = 1f - Mathf.Clamp01(_timer / _duration);
            transform.localScale = Vector3.Lerp(_baseScale * 0.65f, _baseScale * 1.65f, progress);

            if (_sr != null)
            {
                Color c = _baseColor;
                c.a = _baseColor.a * (1f - progress);
                _sr.color = c;
            }

            if (_timer <= 0f)
            {
                _onFinished?.Invoke(this);
            }
        }
    }
}
