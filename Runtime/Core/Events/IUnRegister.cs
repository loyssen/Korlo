using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>注销句柄。RegisterEvent/Register 的返回物，调用 <see cref="UnRegister"/> 取消订阅。</summary>
    public interface IUnRegister
    {
        void UnRegister();
    }

    /// <summary>注销句柄清单宿主（批量注销场景）。</summary>
    public interface IUnRegisterList
    {
        List<IUnRegister> UnregisterList { get; }
    }

    public static class UnRegisterListExtensions
    {
        public static void AddToUnregisterList(this IUnRegister self, IUnRegisterList unRegisterList) =>
            unRegisterList.UnregisterList.Add(self);

        public static void UnRegisterAll(this IUnRegisterList self)
        {
            foreach (var unRegister in self.UnregisterList)
                unRegister.UnRegister();
            self.UnregisterList.Clear();
        }
    }

    /// <summary>以委托构造的注销句柄。</summary>
    public sealed class CustomUnRegister : IUnRegister
    {
        private Action? _onUnRegister;

        public CustomUnRegister(Action onUnRegister) => _onUnRegister = onUnRegister;

        public void UnRegister()
        {
            _onUnRegister?.Invoke();
            _onUnRegister = null;
        }
    }
}
