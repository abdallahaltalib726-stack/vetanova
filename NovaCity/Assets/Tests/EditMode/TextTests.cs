using NUnit.Framework;
using Vetanova.Text;

namespace Vetanova.Tests
{
    public class TextTests
    {
        [Test]
        public void Shape_JoinsLetters()
        {
            // "كشك" (kiosk): kaf initial, sheen medial, kaf final
            Assert.AreEqual("ﻛﺸﻚ", ArabicShaper.Shape("كشك"));
        }

        [Test]
        public void Shape_RightJoiningLetterBreaksWord()
        {
            // "دار": dal isolated, alef isolated (dal does not join forward), reh isolated
            Assert.AreEqual("ﺩﺍﺭ", ArabicShaper.Shape("دار"));
        }

        [Test]
        public void Shape_LamAlefLigature()
        {
            Assert.AreEqual("ﻻ", ArabicShaper.Shape("لا"));
            // "سلام": seen initial, lam-alef final ligature, meem isolated
            Assert.AreEqual("ﺳﻼﻡ", ArabicShaper.Shape("سلام"));
        }

        [Test]
        public void Shape_DropsVowelMarks()
        {
            // A kasra between two letters is removed and the letters still join.
            Assert.AreEqual(ArabicShaper.Shape("بع"), ArabicShaper.Shape("بِع"));
            Assert.AreEqual("ﺑﻊ", ArabicShaper.Shape("بِع"));
        }

        [Test]
        public void Shape_LeavesLatinAlone()
        {
            Assert.AreEqual("Juice stand 3", ArabicShaper.Shape("Juice stand 3"));
        }

        [Test]
        public void Visual_ReversesArabicButKeepsNumbers()
        {
            // Logical "ab 120" with Arabic letters a=ا b=ب -> visual "120 ba"
            string logical = "اب 120";
            Assert.AreEqual("120 با", Bidi.ToVisual(logical));
        }

        [Test]
        public void Visual_KeepsPercentWithNumber()
        {
            string logical = "ا 92%";
            Assert.AreEqual("92% ا", Bidi.ToVisual(logical));
        }

        [Test]
        public void Visual_KeepsLatinWordsInOrder()
        {
            string logical = "ا Nova City ب";
            Assert.AreEqual("ب Nova City ا", Bidi.ToVisual(logical));
        }

        [Test]
        public void Visual_MirrorsBrackets()
        {
            // In RTL the opening bracket sits to the right of the word, so it is drawn as ")".
            Assert.AreEqual("(ا)", Bidi.ToVisual("(ا)"));
            Assert.AreEqual("(ب ا)", Bidi.ToVisual("(ا ب)"));
        }
    }
}
