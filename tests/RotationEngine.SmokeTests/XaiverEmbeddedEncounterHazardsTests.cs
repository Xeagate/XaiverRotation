using System.Numerics;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverEmbeddedEncounterHazardsTests
{
    public static void Run()
    {
        static XaiverEmbeddedEncounterHazards.Rule Require(uint duty, uint caster, uint action) =>
            XaiverEmbeddedEncounterHazards.Find(duty, caster, action)
                ?? throw new Exception($"Missing supported encounter cast {duty}/{caster}/{action}.");
        if (XaiverEmbeddedEncounterHazards.Find(56, 0xCF, 455) is not null ||
            XaiverEmbeddedEncounterHazards.Find(56, 0xCF, 733) is not null ||
            XaiverEmbeddedEncounterHazards.Find(57, 0x191, 733) is not null ||
            XaiverEmbeddedEncounterHazards.Find(58, 0xEF, 667) is not null ||
            XaiverEmbeddedEncounterHazards.IsSupported(0))
            throw new Exception("Do not treat visual-only, misidentified or complex mechanics as simple shapes.");

        foreach (var id in new uint[] { 733, 734 })
        {
            var cast = Require(56, 0x191, id);
            var ground = new Vector3(12, 3, 2);
            if (!cast.GroundTarget || cast.Contains(ground + 8 * Vector3.UnitX, ground, float.NaN) != true ||
                cast.Contains(ground + 8.1f * Vector3.UnitX, ground, 0) != false ||
                cast.Contains(ground + 3 * Vector3.UnitY, ground, 0) is not null)
                throw new Exception("Ifrit helper AoEs require the ground center and compatible height.");
        }

        var landslide = Require(57, 0xF6, 650);
        if (landslide.GroundTarget || landslide.Contains(new(2, 0, 39), Vector3.Zero, 0) != true ||
            landslide.Contains(new(4, 0, 39), Vector3.Zero, 0) != false ||
            landslide.Contains(new(0, 0, -1), Vector3.Zero, 0) != false ||
            landslide.Contains(new(39, 0, 0), Vector3.Zero, MathF.PI / 2) != true ||
            landslide.Contains(Vector3.UnitZ, Vector3.Zero, float.NaN) is not null ||
            Require(57, 0x1B2, 973).Range != 6)
            throw new Exception("Titan rectangle must use cast heading, not target position.");

        if (Require(58, 0xEF, 659).Contains(new(7, 0, 5), Vector3.Zero, 0) != false ||
            Require(58, 0xEF, 660).Contains(new(7, 0, 5), Vector3.Zero, 0) != true ||
            Require(58, 0xEF, 661).Contains(new(0, 0, -20), Vector3.Zero, 0) != true ||
            Require(58, 0xEF, 661).Contains(new(float.PositiveInfinity, 0, 0), Vector3.Zero, 0) is not null)
            throw new Exception("Garuda cone widths are cast-specific; circle ignores facing.");
    }
}
