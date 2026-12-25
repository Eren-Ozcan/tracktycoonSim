using NUnit.Framework;
using TrackTycoon.Core.Settings;
using TrackTycoon.Core.Texts;

namespace TrackTycoon.Tests
{
    public class GameSettingsTests
    {
        [Test]
        public void BadValues_AreBroughtIntoRange()
        {
            GameSettings settings = new GameSettings
            {
                Language = null, LookSpeed = float.NaN, FieldOfView = 500f, Window = "Sideways", Width = -5, Height = 99999, Keys = null,
            }.Checked();
            Assert.That(settings.LanguageOr(Language.English), Is.EqualTo(Language.English));
            Assert.That(settings.LookSpeed, Is.EqualTo(1f));
            Assert.That(settings.FieldOfView, Is.EqualTo(GameSettings.WidestView));
            Assert.That(settings.WindowMode, Is.EqualTo(WindowMode.Borderless));
            Assert.That((settings.Width, settings.Height), Is.EqualTo((0, 0)));
            Assert.That(settings.Keys, Is.Empty);
        }

        [Test]
        public void GoodValues_StayAsTheyAre()
        {
            GameSettings settings = new GameSettings { Language = "Turkish", LookSpeed = 0.25f, FieldOfView = 60f, Window = "Windowed", Width = 1280, Height = 720 }.Checked();
            Assert.That(settings.LanguageOr(Language.English), Is.EqualTo(Language.Turkish));
            Assert.That((settings.LookSpeed, settings.FieldOfView, settings.WindowMode, settings.Width, settings.Height), Is.EqualTo((0.25f, 60f, WindowMode.Windowed, 1280, 720)));
        }
    }
}
