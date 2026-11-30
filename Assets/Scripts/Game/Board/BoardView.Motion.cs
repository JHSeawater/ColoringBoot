using System;
using System.Collections;
using ColoringBoot.Core;
using UnityEngine;

namespace ColoringBoot.Game
{
    // BoardView 연출(Phase 7.4) — 붓질 물결 · 클리어 반응 · 막힘 흔들림 (값은 MotionSettings, 필드는 BoardView.cs)
    public sealed partial class BoardView
    {
        // 붓질 물결: Render 뒤에 부른다. cells = 붓이 지나간 칸(출발 쪽부터, PuzzleSession.Trace), before = 긋기 전 색, brushes = 칸을 지난 뒤의 붓 색.
        // 지나간 칸을 긋기 전 모습(색 · 마커 · 막힘 링 · 기호)으로 되돌려 두고, 칸마다 차례로 새 모습이 되며 튄다.
        // 붓 표시가 출발 끝 칸부터 끝 칸까지 같은 박자로 지나간다 — 빈 붓으로 지나는 앞부분도 보인다(2026-11-30). slow = 칸 사이 시간 배수(따라 하기는 천천히)
        // mixHold(초) = 색이 묻은 붓이 다른 색을 만나 섞이는 칸에서 멈추는 시간 — 그동안 붓은 옛 색 · 칸은 긋기 전 색이고, 끝나면 함께 섞인 색이 된다(따라 하기만, 2026-12-01)
        // 끝나는 데 걸리는 시간(초)을 돌려준다 — 연출이 없으면 0
        public float PlayStroke(int[] cells, PaintColor[] before, PaintColor[] brushes, int count, float slow = 1f, float mixHold = 0f)
        {
            if (_motion == null || count <= 0) return 0f;
            StopMotion();
            Array.Copy(cells, _waveCells, count);
            Array.Copy(before, _waveBefore, count);
            Array.Copy(brushes, _waveBrushes, count);
            _waveCount = count;
            _waveStep = _motion.StrokeStep * slow;
            _waveHold = mixHold;
            float at = 0f;
            for (int k = 0; k < count; k++)
            {
                if (k > 0) at += _waveStep;
                if (k > 0 && brushes[k - 1] != PaintColor.Empty && brushes[k] != brushes[k - 1]) at += mixHold;
                _waveAt[k] = at;
                DrawCell(_waveCells[k], _waveBefore[k]);
            }
            _motionRoutine = StartCoroutine(Wave());
            return at + _motion.PopSeconds;
        }

        // 클리어: 모든 칸이 차례로 튄다
        public float PlayClear()
        {
            if (_motion == null) return 0f;
            StopMotion();
            _motionRoutine = StartCoroutine(Ripple());
            return (_cells.Length - 1) * _motion.ClearStep + _motion.ClearPopSeconds;
        }

        // 막힘: 보드가 좌우로 흔들리다 멈춘다
        public float PlayShake()
        {
            if (_motion == null) return 0f;
            StopMotion();
            _motionRoutine = StartCoroutine(Shake());
            return _motion.ShakeSeconds;
        }

        private IEnumerator Wave()
        {
            float step = _waveStep, pop = _motion.PopSeconds;
            float total = _waveAt[_waveCount - 1] + pop;
            bool brush = _waveBrush != null && _waveCount > 1;
            Vector2 exit = brush ? (_centers[_waveCells[_waveCount - 1]] - _centers[_waveCells[0]]).normalized * (TrailOvershoot * _radius) : Vector2.zero;
            int next = 0;   // 물결이 아직 닿지 않은 첫 칸 — 여기부터는 긋기 전 모습
            for (float time = 0f; time < total; time += Time.unscaledDeltaTime)
            {
                // 물결이 닿은 칸은 새 모습으로 — 색 · 마커 · 막힘 링 · 기호 함께(칸마다 한 번)
                for (; next < _waveCount && time >= _waveAt[next]; next++)
                {
                    int cell = _waveCells[next];
                    PaintColor now = _session.ColorAt(cell);
                    DrawCell(cell, now);
                    if (now != _waveBefore[next]) CellPainted?.Invoke();
                }
                for (int k = 0; k < _waveCount; k++)
                {
                    bool changed = _session.ColorAt(_waveCells[k]) != _waveBefore[k];
                    _cells[_waveCells[k]].transform.localScale = Vector3.one * (changed ? Pop(time - _waveAt[k], pop, _motion.PopScale) : 1f);
                }
                if (brush)
                {
                    // 붓은 마지막으로 칠한 칸(at)에서 다음 칸으로 step 동안 간다. 다음 칸이 섞이는 칸이면 닿은 뒤 칠할 때까지 멈춰 커졌다 돌아온다(붓 색은 아직 옛 색).
                    // 끝 칸을 지나면 줄 밖으로 나가며 흐려진다
                    int at = next - 1;
                    Vector2 from = _centers[_waveCells[at]];
                    bool last = at == _waveCount - 1;
                    float since = time - _waveAt[at];
                    float part = Mathf.Clamp01(since / (last ? pop : step));
                    Vector2 to = last ? from + exit : _centers[_waveCells[at + 1]];
                    PlaceBrush(_waveBrush, _waveBrushTip, Vector2.Lerp(from, to, part), _waveBrushes[at], last ? 1f - part : 1f);
                    _waveBrush.rectTransform.localScale = Vector3.one * (last ? 1f : Pop(since - step, _waveHold, BrushPulse));
                }
                yield return null;
            }
            FinishMotion();
        }

        private IEnumerator Ripple()
        {
            float step = _motion.ClearStep, pop = _motion.ClearPopSeconds;
            float total = (_cells.Length - 1) * step + pop;
            int next = 0;   // 아직 커지지 않은 첫 칸
            for (float time = 0f; time < total; time += Time.unscaledDeltaTime)
            {
                for (int i = 0; i < _cells.Length; i++)
                    _cells[i].transform.localScale = Vector3.one * Pop(time - i * step, pop, _motion.ClearPopScale);
                for (; next < _cells.Length && time >= next * step; next++) ClearCellPopped?.Invoke();
                yield return null;
            }
            FinishMotion();
        }

        private IEnumerator Shake()
        {
            float seconds = _motion.ShakeSeconds;
            for (float time = 0f; time < seconds; time += Time.unscaledDeltaTime)
            {
                float k = time / seconds;
                float x = _motion.ShakeAmplitude * Mathf.Sin(k * _motion.ShakeCycles * 2f * Mathf.PI) * (1f - k);
                _rect.anchoredPosition = _basePosition + new Vector2(x, 0f);
                yield return null;
            }
            FinishMotion();
        }

        // local초 지난 칸의 크기: 0 → 1 → 0을 반 사인으로(시작 전 · 끝난 뒤는 1)
        private static float Pop(float local, float seconds, float scale) =>
            local <= 0f || local >= seconds ? 1f : 1f + (scale - 1f) * Mathf.Sin(local / seconds * Mathf.PI);

        // 연출을 끝난 모습으로: 크기 · 위치 원래대로, 물결 중이던 칸은 지금 상태로
        private void StopMotion()
        {
            if (_motionRoutine == null) return;
            StopCoroutine(_motionRoutine);
            FinishMotion();
        }

        private void FinishMotion()
        {
            _motionRoutine = null;
            if (_cells == null) return;
            for (int k = 0; k < _waveCount; k++) DrawCell(_waveCells[k], _session.ColorAt(_waveCells[k]));
            _waveCount = 0;
            if (_waveBrush != null) _waveBrush.gameObject.SetActive(false);
            foreach (CellView cell in _cells) cell.transform.localScale = Vector3.one;
            _rect.anchoredPosition = _basePosition;
        }
    }
}
