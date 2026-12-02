using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>12-02 Steam Deck: key names on screen become pad buttons while the pad is in use (glyph rule).</summary>
    public class GamepadTests
    {
        [TearDown] public void Keyboard() => GamepadBridge.SetActiveForTests(false);

        [Test]
        public void Key_names_become_pad_buttons_only_while_the_pad_is_in_use()
        {
            const string line = "점화 가능 [Space] · 돌아가기 (Esc) · 화면 숨김 F2 · Q/E 넘기기 · 도감 [J]";
            Assert.That(GamepadBridge.SwapKeys(line), Is.EqualTo(line), "keyboard: unchanged");
            GamepadBridge.SetActiveForTests(true);
            Assert.That(GamepadBridge.SwapKeys(line), Is.EqualTo("점화 가능 [RT] · 돌아가기 (B) · 화면 숨김 R3 · LB/RB 넘기기 · 도감 [↑]"));
            Assert.That(GamepadBridge.SwapKeys("Escape · F20 · Spaces"), Is.EqualTo("Escape · F20 · Spaces"), "whole words only");
        }

        [Test]
        public void Every_hud_menu_key_has_a_pad_button()
        {
            foreach (var k in new[] { "I", "R", "T", "Y", "J", "U", "G", "Esc", "H", "C" })
                Assert.That(GamepadBridge.Glyph(k), Is.Not.Null, k);
        }
    }
}
