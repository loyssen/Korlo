using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 实时累计属性——持有只增不减的累计值，按固定时间间隔自动快照，
    /// 支持查询任意历史时间段的增量与平均速率。
    /// 支持 int/float/double/long（经 Convert 转换）；时间由外部 Tick(deltaTime) 驱动（引擎无关）。
    /// </summary>
    public class RealtimeSumProperty<T> where T : struct
    {
        // ── 时间轴快照 ──
        private readonly List<T> _snapshots;
        private T _value;
        private float _timer;
        private readonly int _timeScale;
        private readonly int _maxSnapshots;
        private bool _initialized;
        private Action<T>? _onChanged;
        private Action? _onTimer;

        /// <summary>
        /// 构造累计属性。
        /// </summary>
        /// <param name="timeScale">快照间隔（秒），默认 1</param>
        /// <param name="maxHistoryHours">最长记录时间（小时），超出后滚动覆盖，默认 16</param>
        public RealtimeSumProperty(int timeScale = 1, int maxHistoryHours = 16)
        {
            _timeScale = Math.Max(1, timeScale);
            _maxSnapshots = maxHistoryHours * 3600 / _timeScale;
            _snapshots = new List<T>(Math.Max(64, _maxSnapshots));
        }

        /// <summary>
        /// 当前累计值。赋值时自动计算 LastestIncrement 并触发变更回调与首帧快照。
        /// </summary>
        public T Value
        {
            get => _value;
            set
            {
                var diff = Convert.ToDouble(value) - Convert.ToDouble(_value);
                LastestIncrement = (T)Convert.ChangeType(diff, typeof(T));
                _value = value;
                _onChanged?.Invoke(_value);

                if (!_initialized)
                {
                    _initialized = true;
                    _snapshots.Add(_value);
                }
            }
        }

        /// <summary>最近一次增量（由 Value 赋值自动计算）。</summary>
        public T LastestIncrement { get; private set; }

        /// <summary>累加值（同时更新 LastestIncrement）。</summary>
        public void Add(T amount)
        {
            var sum = Convert.ToDouble(_value) + Convert.ToDouble(amount);
            Value = (T)Convert.ChangeType(sum, typeof(T));
        }

        /// <summary>
        /// 每帧调用，驱动快照记录（间隔 m_TimeScale 秒追加一次，超限滚动覆盖最旧）。
        /// </summary>
        /// <param name="deltaTime">帧间隔（秒）</param>
        public void Tick(float deltaTime)
        {
            if (!_initialized) return;
            _timer += deltaTime;
            if (_timer >= _timeScale)
            {
                _snapshots.Add(_value);
                if (_snapshots.Count > _maxSnapshots)
                    _snapshots.RemoveAt(0);
                _timer -= _timeScale;
                _onTimer?.Invoke();
            }
        }

        /// <summary>前 preTime 秒的增量总和。</summary>
        public T this[int preTime] => RangeValue(preTime, 0);

        /// <summary>从 sufTime 到 preTime 秒前这段时间段的增量总和。</summary>
        public T this[int preTime, int sufTime] => RangeValue(preTime, sufTime);

        /// <summary>计算指定时间段的增量（快照差值）。</summary>
        private T RangeValue(int preTime, int sufTime)
        {
            if (_snapshots.Count < 2) return default!;

            var endIdx = _snapshots.Count - 1 - sufTime / _timeScale;
            var startIdx = _snapshots.Count - 1 - preTime / _timeScale;

            if (startIdx < 0) startIdx = 0;
            if (endIdx >= _snapshots.Count) endIdx = _snapshots.Count - 1;
            if (startIdx >= endIdx) return default!;

            var delta = Convert.ToDouble(_snapshots[endIdx]) - Convert.ToDouble(_snapshots[startIdx]);
            return (T)Convert.ChangeType(delta, typeof(T));
        }

        /// <summary>前 preTime 秒的平均每秒速率。</summary>
        public double GetAveInPreTime(int preTime) => GetAveInTime(preTime, 0);

        /// <summary>从 sufTime 到 preTime 秒前这段时间段的平均每秒速率。</summary>
        public double GetAveInTime(int preTime, int sufTime)
        {
            var sum = Convert.ToDouble(RangeValue(preTime, sufTime));
            var period = preTime - sufTime;
            return period > 0 ? sum / period : sum;
        }

        /// <summary>重置：清空当前值、增量与历史快照。</summary>
        public void ClearSum()
        {
            _value = default!;
            _initialized = false;
            LastestIncrement = default!;
            _snapshots.Clear();
            _timer = 0f;
        }

        /// <summary>注册值变更回调（可多重订阅）。</summary>
        public void Register(Action<T> onChanged) => _onChanged += onChanged;

        /// <summary>
        /// 注册快照定时器回调（每次快照时触发）。
        /// 注：方法名 Reigster 为历史拼写沿用（源工程消费方依赖此名），正确拼写见 <see cref="Register"/>。
        /// </summary>
        public void ReigsterTimer(Action action) => _onTimer += action;
    }
}
