using UnityEngine;

public class FpsLogger : MonoBehaviour
{
    [Tooltip("Co ile sekund zapisywać pomiar")]
    public float interval = 10f;

    private float _elapsed;
    private int _frames;
    private float _worstFrame;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        _elapsed += dt;
        _frames++;
        if (dt > _worstFrame) _worstFrame = dt;

        if (_elapsed >= interval)
        {
            float avgFps = _frames / _elapsed;
            Debug.Log($"[FPS] średnio {avgFps:F1} kl./s, najdłuższa klatka {_worstFrame * 1000f:F0} ms " +
                      $"(min. chwilowe {1f / _worstFrame:F1} kl./s), okres {_elapsed:F1} s");
            _elapsed = 0f;
            _frames = 0;
            _worstFrame = 0f;
        }
    }
}