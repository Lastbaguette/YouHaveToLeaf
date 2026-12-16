using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace YouHaveToLeaf.Gameplay.Input
{
    /// <summary>
    /// Normalizes touch and mouse pointer events into pointer touch, slide, and release callbacks.
    /// </summary>
    public sealed class PointerInputHandler
    {
        private const int MousePointerId = -1;

        private readonly Dictionary<int, Vector2> lastTouchPositions = new();
        private readonly Action<Vector2> onPointerDown;
        private readonly Action<Vector2> onPointerDownOrMove;
        private readonly Action<Vector2, Vector2> onPointerSlide;
        private readonly Action onPointerReleased;

        public PointerInputHandler(
            Action<Vector2> onPointerDownOrMove,
            Action<Vector2, Vector2> onPointerSlide,
            Action onPointerReleased,
            Action<Vector2> onPointerDown = null)
        {
            this.onPointerDownOrMove = onPointerDownOrMove;
            this.onPointerSlide = onPointerSlide;
            this.onPointerReleased = onPointerReleased;
            this.onPointerDown = onPointerDown;
        }

        public void ProcessInput()
        {
            HandleTouchInput();
            HandleMouseInput();
        }

        private void HandleTouchInput()
        {
            for (int i = 0; i < UnityEngine.Input.touchCount; i++)
            {
                UnityEngine.Touch touch = UnityEngine.Input.GetTouch(i);
                int fingerId = touch.fingerId;

                if (touch.phase == UnityEngine.TouchPhase.Began)
                {
                    lastTouchPositions[fingerId] = touch.position;
                    onPointerDown?.Invoke(touch.position);
                    onPointerDownOrMove?.Invoke(touch.position);
                    continue;
                }

                if (!lastTouchPositions.TryGetValue(fingerId, out Vector2 lastPos))
                {
                    lastTouchPositions[fingerId] = touch.position;
                    continue;
                }

                if (touch.phase == UnityEngine.TouchPhase.Moved)
                {
                    onPointerDownOrMove?.Invoke(touch.position);
                    onPointerSlide?.Invoke(lastPos, touch.position);
                    lastTouchPositions[fingerId] = touch.position;
                }

                if (touch.phase == UnityEngine.TouchPhase.Ended || touch.phase == UnityEngine.TouchPhase.Canceled)
                {
                    lastTouchPositions.Remove(fingerId);
                    onPointerReleased?.Invoke();
                }
            }
        }

        private void HandleMouseInput()
        {
            bool mouseDown = IsPrimaryMouseDown();
            bool mouseHeld = IsPrimaryMouseHeld();
            bool mouseUp = IsPrimaryMouseUp();
            Vector2 mousePos = GetMouseScreenPosition();

            if (mouseDown)
            {
                lastTouchPositions[MousePointerId] = mousePos;
                onPointerDown?.Invoke(mousePos);
                onPointerDownOrMove?.Invoke(mousePos);
            }

            if (mouseHeld && lastTouchPositions.TryGetValue(MousePointerId, out Vector2 lastMousePos))
            {
                onPointerDownOrMove?.Invoke(mousePos);
                onPointerSlide?.Invoke(lastMousePos, mousePos);
                lastTouchPositions[MousePointerId] = mousePos;
            }

            if (mouseUp)
            {
                lastTouchPositions.Remove(MousePointerId);
                onPointerReleased?.Invoke();
            }
        }

        private static Vector2 GetMouseScreenPosition()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                return Mouse.current.position.ReadValue();
            }
#endif
            return UnityEngine.Input.mousePosition;
        }

        private static bool IsPrimaryMouseDown()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                return Mouse.current.leftButton.wasPressedThisFrame;
            }
#endif
            return UnityEngine.Input.GetMouseButtonDown(0);
        }

        private static bool IsPrimaryMouseHeld()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                return Mouse.current.leftButton.isPressed;
            }
#endif
            return UnityEngine.Input.GetMouseButton(0);
        }

        private static bool IsPrimaryMouseUp()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                return Mouse.current.leftButton.wasReleasedThisFrame;
            }
#endif
            return UnityEngine.Input.GetMouseButtonUp(0);
        }
    }
}
