using UnityEngine;
using UnityEngine.EventSystems;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;

namespace DiscoFootball.Presentation
{
    /// <summary>
    /// Điều khiển chuột Kéo-Chuyền / Kéo-Sút (Chuột trái) + Kích hoạt Skill chiến thuật (Chuột phải).
    /// Nhận phụ thuộc trực tiếp qua BindDependencies từ Composition Root (không gọi Singleton toàn cục).
    /// </summary>
    public class DragFlickController : MonoBehaviour
    {
        [SerializeField] private float maxDragDistance = 2.1f;
        [SerializeField] private float maxFlickImpulse = 10.8f;
        [SerializeField] private float pickRadius = 1.15f;

        private GameBootstrapper _game;
        private IAudioService _audio;
        private Camera _cam;
        private LineRenderer _aimLine;
        private LineRenderer _pullLine;
        private PlayerDisc _draggingDisc;
        private bool _isDragging;

        public void BindDependencies(GameBootstrapper game, IAudioService audio)
        {
            _game = game;
            _audio = audio;
        }

        private void Awake()
        {
            ResolveCamera();
            CreateAimLines();
        }

        private void ResolveCamera()
        {
            if (_cam != null) return;
            _cam = Camera.main;
            if (_cam == null) _cam = FindAnyObjectByType<Camera>();
        }

        private void Update()
        {
            if (_game == null) _game = GetComponent<GameBootstrapper>();
            if (_game == null || _game.Runner == null) return;

            if (_game.StateMachine.CurrentState != MatchState.Playing)
            {
                CancelDrag();
                return;
            }

            // Chuột phải kích hoạt Skill chiến thuật trên cầu thủ đang điều khiển
            if (Input.GetMouseButtonDown(1))
            {
                if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
                {
                    _game.TryActivateHumanSkill(_game.ActiveBlueDisc);
                }
            }

            if (_game.ActiveControlScheme == ControlScheme.WasdRealTime)
            {
                CancelDrag();
                return;
            }

            ResolveCamera();
            if (_cam == null) return;

            if (Input.GetMouseButtonDown(0))
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                    return;

                Vector2 mouseWorld = GetMouseWorld();
                PlayerDisc picked = _game.PickControllableDiscNear(mouseWorld, pickRadius);
                if (picked != null)
                {
                    _draggingDisc = picked;
                    _isDragging = true;
                    _game.SelectHumanDisc(picked);
                }
            }

            if (_isDragging && _draggingDisc != null)
            {
                Vector2 currentMouse = GetMouseWorld();
                Vector2 discCenter = new Vector2(_draggingDisc.Position.X, _draggingDisc.Position.Y);
                Vector2 pullVec = currentMouse - discCenter;
                if (pullVec.magnitude > maxDragDistance)
                    pullVec = pullVec.normalized * maxDragDistance;

                float ratio = Mathf.Clamp01(pullVec.magnitude / maxDragDistance);
                DrawAimVisuals(discCenter, pullVec, ratio);

                if (Input.GetMouseButtonUp(0))
                {
                    if (pullVec.magnitude > 0.10f)
                    {
                        var cmd = new FlickDiscCommand(
                            _draggingDisc,
                            new Vector2D(pullVec.x, pullVec.y),
                            maxDragDistance,
                            maxFlickImpulse);
                        _game.Runner.ExecuteCommand(cmd);
                        _audio?.PlayKick();
                    }
                    CancelDrag();
                }
            }
        }

        private Vector2 GetMouseWorld()
        {
            Vector3 mp = Input.mousePosition;
            mp.z = Mathf.Abs(_cam.transform.position.z);
            Vector3 wp = _cam.ScreenToWorldPoint(mp);
            return new Vector2(wp.x, wp.y);
        }

        private void DrawAimVisuals(Vector2 center, Vector2 pullVec, float ratio)
        {
            if (_aimLine == null || _pullLine == null) return;
            Vector2 shootDir = pullVec.sqrMagnitude > 1e-5f ? -pullVec.normalized : Vector2.right;
            float aimLen = ratio * 2.5f;

            Color c = Color.Lerp(new Color(0.95f, 0.98f, 1f, 0.80f), new Color(1f, 0.85f, 0.35f, 0.88f), ratio);

            _aimLine.enabled = true;
            _aimLine.startColor = c;
            _aimLine.endColor = new Color(c.r, c.g, c.b, 0.12f);
            _aimLine.SetPosition(0, new Vector3(center.x, center.y, -0.1f));
            _aimLine.SetPosition(1, new Vector3(center.x + shootDir.x * aimLen, center.y + shootDir.y * aimLen, -0.1f));

            _pullLine.enabled = true;
            _pullLine.SetPosition(0, new Vector3(center.x, center.y, -0.1f));
            _pullLine.SetPosition(1, new Vector3(center.x + pullVec.x, center.y + pullVec.y, -0.1f));
        }

        private void CancelDrag()
        {
            _isDragging = false;
            _draggingDisc = null;
            if (_aimLine != null) _aimLine.enabled = false;
            if (_pullLine != null) _pullLine.enabled = false;
        }

        private void CreateAimLines()
        {
            Shader lineShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (lineShader == null) lineShader = Shader.Find("Sprites/Default");
            Material mat = lineShader != null ? new Material(lineShader) : null;

            var aimGo = new GameObject("TacticalAimLine");
            aimGo.transform.SetParent(transform, false);
            _aimLine = aimGo.AddComponent<LineRenderer>();
            _aimLine.positionCount = 2;
            _aimLine.startWidth = 0.09f;
            _aimLine.endWidth = 0.025f;
            _aimLine.sortingOrder = 12;
            if (mat != null) _aimLine.material = mat;
            _aimLine.enabled = false;

            var pullGo = new GameObject("TacticalPullLine");
            pullGo.transform.SetParent(transform, false);
            _pullLine = pullGo.AddComponent<LineRenderer>();
            _pullLine.positionCount = 2;
            _pullLine.startWidth = 0.05f;
            _pullLine.endWidth = 0.05f;
            _pullLine.startColor = new Color(1f, 1f, 1f, 0.35f);
            _pullLine.endColor = new Color(1f, 1f, 1f, 0.10f);
            _pullLine.sortingOrder = 11;
            if (mat != null) _pullLine.material = mat;
            _pullLine.enabled = false;
        }
    }
}
