using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 12-01 다국어: the GUI's text component. Whatever Korean the code sets is shown through <see cref="Loc.T"/>, so the
    /// thousands of labels, tooltips and notices built across the panels need no change to appear translated. In Korean it
    /// is a plain <see cref="Text"/>.
    /// 12-02 Steam Deck: key names in the line show as pad buttons while the pad is in use (<see cref="GamepadBridge"/>),
    /// and every label rewrites itself when the input changes.
    /// </summary>
    public sealed class LText : Text
    {
        string _src;

        public override string text
        {
            get => base.text;
            set { _src = value; base.text = GamepadBridge.SwapKeys(Loc.T(value)); }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            GamepadBridge.Changed += Rewrite;
            if (_src != null) Rewrite();
        }

        protected override void OnDisable()
        {
            GamepadBridge.Changed -= Rewrite;
            base.OnDisable();
        }

        void Rewrite()
        {
            if (_src == null) return;
            string shown = GamepadBridge.SwapKeys(Loc.T(_src));
            if (shown != base.text) base.text = shown;
        }
    }
}
