using Lanternkeeper.View;
using NUnit.Framework;
using UnityEngine;

namespace Lanternkeeper.Tests
{
    /// <summary>Sprite-stacking plan SS-3: a baked swing clip (13 frames, −30°..+30°) is picked by the rock's angle.</summary>
    public class SpriteStackTests
    {
        static SpriteCatalog CatalogWithSwing(out Sprite[] frames)
        {
            var tex = new Texture2D(4, 4);
            frames = new Sprite[13];
            for (int i = 0; i < frames.Length; i++) frames[i] = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            var c = ScriptableObject.CreateInstance<SpriteCatalog>();
            c.entries.Add(new SpriteCatalog.Entry { key = "vfx/relic_item_x/whole", sprites = frames, frames = frames.Length, loop = true });
            return c;
        }

        [Test]
        public void Swing_starts_level_and_reaches_both_ends()
        {
            var c = CatalogWithSwing(out var f);
            Assert.That(DropView.SwingFrame(c, "icon/item_x", 0f), Is.SameAs(f[6]));                              // 0°
            Assert.That(DropView.SwingFrame(c, "icon/item_x", DropView.SwingPeriod * 0.25f), Is.SameAs(f[12]));   // +30°
            Assert.That(DropView.SwingFrame(c, "icon/item_x", DropView.SwingPeriod * 0.75f), Is.SameAs(f[0]));    // −30°
        }

        [Test]
        public void No_swing_without_a_baked_clip()
        {
            var c = CatalogWithSwing(out _);
            Assert.That(DropView.SwingFrame(c, "icon/item_y", 0f), Is.Null);
            Assert.That(DropView.SwingFrame(c, "ui/dot", 0f), Is.Null);
            Assert.That(DropView.SwingFrame(c, null, 0f), Is.Null);
        }
    }
}
