using System.Collections.Generic;
using UnityEngine;
using DiscoFootball.Core.Domain;
using DiscoFootball.Infrastructure;

namespace DiscoFootball.Presentation
{
    /// <summary>
    /// Quản lý trực quan hóa 5 mặt sân:
    /// - Sân 1 (Classic): Sân cỏ truyền thống 100% thông thoáng (0 vật cản, khung thành tĩnh).
    /// - 4 sân đặc biệt (Ice, NeonDisco, Street, NarrowTurbo): Hiển thị rõ vùng băng trơn IcePatch, cột bật tường PinballBumper và gôn di động.
    /// </summary>
    public class ArenaViewController : MonoBehaviour
    {
        private SpriteRenderer _pitchRenderer;
        private Transform _obstacleRoot;
        private readonly List<GameObject> _spawnedVisuals = new List<GameObject>();

        private Transform _leftTopPostMarker;
        private Transform _leftBottomPostMarker;
        private Transform _rightTopPostMarker;
        private Transform _rightBottomPostMarker;

        public void Initialize(SpriteRenderer pitchRenderer = null)
        {
            _pitchRenderer = pitchRenderer;
            if (_pitchRenderer == null)
            {
                GameObject pitchObj = GameObject.Find("Stadium_Pitch");
                if (pitchObj != null) _pitchRenderer = pitchObj.GetComponent<SpriteRenderer>();
            }

            if (_obstacleRoot == null)
            {
                var rootGo = new GameObject("Arena_DynamicProps");
                rootGo.transform.SetParent(transform, false);
                _obstacleRoot = rootGo.transform;
            }
        }

        public void RenderArena(
            string arenaId,
            IReadOnlyList<ObstacleEntity> obstacles,
            GoalFrame leftGoal,
            GoalFrame rightGoal)
        {
            if (_pitchRenderer == null) Initialize();

            Sprite pitchSprite = ResourceSpriteCatalog.LoadPitchSprite(arenaId);
            if (_pitchRenderer != null && pitchSprite != null)
            {
                _pitchRenderer.sprite = pitchSprite;
                Vector2 spriteBounds = pitchSprite.bounds.size;
                if (spriteBounds.x > 0.1f && spriteBounds.y > 0.1f)
                {
                    float scaleX = (18.3478f / spriteBounds.x) * 1.07f;
                    float scaleY = (10.24f / spriteBounds.y) * 1.07f;
                    _pitchRenderer.transform.localScale = new Vector3(scaleX, scaleY, 1f);
                }
            }

            ClearDynamicVisuals();

            if (obstacles != null)
            {
                for (int i = 0; i < obstacles.Count; i++)
                {
                    if (obstacles[i] != null)
                        CreateObstacleVisual(obstacles[i], i);
                }
            }

            _leftTopPostMarker = CreateWhiteGoalPost("Post_L_Top");
            _leftBottomPostMarker = CreateWhiteGoalPost("Post_L_Bot");
            _rightTopPostMarker = CreateWhiteGoalPost("Post_R_Top");
            _rightBottomPostMarker = CreateWhiteGoalPost("Post_R_Bot");
            SyncGoalPosts(leftGoal, rightGoal);
        }

        private void CreateObstacleVisual(ObstacleEntity obs, int index)
        {
            var go = new GameObject($"Obstacle_{obs.Type}_{index}");
            go.transform.SetParent(_obstacleRoot, false);
            go.transform.position = new Vector3(obs.Position.X, obs.Position.Y, 0.05f);

            var sr = go.AddComponent<SpriteRenderer>();
            float diameter = obs.Radius * 2f;

            if (obs.Kind == ObstacleKind.IcePatch)
            {
                Sprite zoneSp = ResourceSpriteCatalog.LoadObstacleSprite("GoalPost_Cap");
                if (zoneSp == null) zoneSp = ResourceSpriteCatalog.LoadAimRingSprite();
                sr.sprite = zoneSp;
                sr.color = new Color(0.58f, 0.93f, 1f, 0.24f);
                sr.sortingOrder = 1;

                var rimGo = new GameObject("ZoneRim");
                rimGo.transform.SetParent(go.transform, false);
                var rimSr = rimGo.AddComponent<SpriteRenderer>();
                rimSr.sprite = ResourceSpriteCatalog.LoadAimRingSprite();
                rimSr.color = new Color(0.75f, 0.96f, 1f, 0.45f);
                rimSr.sortingOrder = 2;
                if (rimSr.sprite != null && sr.sprite != null)
                {
                    float rimRatio = sr.sprite.bounds.size.x / Mathf.Max(0.05f, rimSr.sprite.bounds.size.x);
                    rimGo.transform.localScale = new Vector3(rimRatio, rimRatio, 1f);
                }
            }
            else
            {
                Sprite postSp = ResourceSpriteCatalog.LoadObstacleSprite("GoalPost_Cap");
                sr.sprite = postSp;
                sr.color = new Color(1f, 0.78f, 0.28f, 0.96f);
                sr.sortingOrder = 4;
            }

            if (sr.sprite != null && sr.sprite.bounds.size.x > 0.05f)
            {
                float s = diameter / sr.sprite.bounds.size.x;
                go.transform.localScale = new Vector3(s, s, 1f);
            }
            else
            {
                go.transform.localScale = new Vector3(diameter, diameter, 1f);
            }

            _spawnedVisuals.Add(go);
        }

        public void SyncGoalPosts(GoalFrame leftGoal, GoalFrame rightGoal)
        {
            if (leftGoal != null)
            {
                if (_leftTopPostMarker != null)
                    _leftTopPostMarker.position = new Vector3(leftGoal.TopPost.X, leftGoal.TopPost.Y, -0.05f);
                if (_leftBottomPostMarker != null)
                    _leftBottomPostMarker.position = new Vector3(leftGoal.BottomPost.X, leftGoal.BottomPost.Y, -0.05f);
            }

            if (rightGoal != null)
            {
                if (_rightTopPostMarker != null)
                    _rightTopPostMarker.position = new Vector3(rightGoal.TopPost.X, rightGoal.TopPost.Y, -0.05f);
                if (_rightBottomPostMarker != null)
                    _rightBottomPostMarker.position = new Vector3(rightGoal.BottomPost.X, rightGoal.BottomPost.Y, -0.05f);
            }
        }

        private Transform CreateWhiteGoalPost(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_obstacleRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            Sprite sp = ResourceSpriteCatalog.LoadObstacleSprite("GoalPost_Cap");
            if (sp != null)
            {
                sr.sprite = sp;
                float s = 0.24f / Mathf.Max(0.05f, sp.bounds.size.x);
                go.transform.localScale = new Vector3(s, s, 1f);
            }
            else
            {
                go.transform.localScale = new Vector3(0.22f, 0.22f, 1f);
            }
            sr.color = Color.white;
            sr.sortingOrder = 4;
            _spawnedVisuals.Add(go);
            return go.transform;
        }

        public void ClearDynamicVisuals()
        {
            for (int i = 0; i < _spawnedVisuals.Count; i++)
            {
                if (_spawnedVisuals[i] != null) Destroy(_spawnedVisuals[i]);
            }
            _spawnedVisuals.Clear();
        }
    }
}
