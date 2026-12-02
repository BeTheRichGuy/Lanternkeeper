using System.Collections.Generic;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>UX plan D4 / gap audit P1-8: the 22 first-time tips are all there, plus one line per class, in current words.</summary>
    public class FirstTipsTests
    {
        [Test]
        public void Catalog_has_the_23_tips_and_four_class_lines()
        {
            int classLines = 0;
            foreach (var t in FirstTips.Catalog) if (t.id.StartsWith("class_")) classLines++;
            Assert.That(classLines, Is.EqualTo(4));
            Assert.That(FirstTips.Catalog.Length - classLines, Is.EqualTo(23)); // 11-25: + the town
            foreach (var id in new[] { "trade", "death2", "ignite" })
                Assert.That(System.Array.Exists(FirstTips.Catalog, t => t.id == id), Is.True, id);
        }

        [Test]
        public void Tips_have_unique_ids_and_short_current_wording()
        {
            var ids = new HashSet<string>();
            foreach (var (id, text) in FirstTips.Catalog)
            {
                Assert.That(ids.Add(id), Is.True, "duplicate id " + id);
                Assert.That(string.IsNullOrWhiteSpace(text), Is.False, id);
                Assert.That(text.Length, Is.LessThanOrEqualTo(110), id + " is too long for one line");
                foreach (var w in new[] { "고리", "잔불 점화", "보라는 고유", "보라색은 고유" })
                    Assert.That(text.Contains(w), Is.False, id + " says \"" + w + "\"");
            }
        }
    }
}
