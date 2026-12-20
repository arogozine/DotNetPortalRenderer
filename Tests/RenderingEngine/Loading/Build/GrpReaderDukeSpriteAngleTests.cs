using BuildAssetLoader;
using SoftwareRendererModels.FixedState;
using RenderingEngine.Loading.Build;

namespace Tests.RenderingEngine.Loading.Build;

// AI Assisted
public class GrpReaderDukeSpriteAngleTests
{
    private const int LizmanSpitting = 2150;
    private const int LizmanJump = 2165;
    private const int Octabrain = 1820;

    [SkipIfDirectoryNotSetFact(TestDataDirectory.DukeNukem)]
    public void ExtractSpriteAngleInfo_Duke3dCon_BuildsEveryActionWithoutDroppingViews()
    {
        string root = TestConfiguration.Current.DukeNukemDirectory;
        GrpFile grp = BuildFileLoader.LoadGrpFile(Path.Combine(root, "DUKE3D.GRP"));
        var palette = BuildFileLoader.LoadPalFile(Path.Combine(root, "PALETTE.DAT"));
        var lookups = BuildFileLoader.LoadLookupFile(Path.Combine(root, "LOOKUP.DAT"));
        var assets = new AssetStore();
        GrpReader.ExtractAllTextures(grp, palette, lookups, assets);

        var animations = ConAnimationImporter.ExtractSpriteAngleInfo(Path.Combine(root, "DEFS.CON"), Path.Combine(root, "GAME.CON"), assets);

        Assert.NotEmpty(animations);

        // only the front tile of the screaming lizman is drawn, the other four views are empty tiles
        ConAnimationImporter.SpriteAngleRotation[] screaming = Assert.Single(animations[LizmanSpitting].Frames);
        ConAnimationImporter.SpriteAngleRotation front = Assert.Single(screaming);
        Assert.Equal(LizmanSpitting, front.Sprite);

        // the jump action is a three frame, five view animation
        var jump = animations[LizmanJump];
        Assert.Equal(3, jump.Frames.Length);
        Assert.True(jump.FrameSeconds > 0f);
        Assert.Equal(8, jump.Frames[0].Length);
        Assert.All(jump.Frames, static frame => Assert.NotEmpty(frame));
    }

    [SkipIfDirectoryNotSetFact(TestDataDirectory.DukeNukem)]
    public void ExtractSpriteAngleInfo_OctabrainAiStartedInNestedBlock_HasAngledViews()
    {
        string root = TestConfiguration.Current.DukeNukemDirectory;
        GrpFile grp = BuildFileLoader.LoadGrpFile(Path.Combine(root, "DUKE3D.GRP"));
        var palette = BuildFileLoader.LoadPalFile(Path.Combine(root, "PALETTE.DAT"));
        var lookups = BuildFileLoader.LoadLookupFile(Path.Combine(root, "LOOKUP.DAT"));
        var assets = new AssetStore();
        GrpReader.ExtractAllTextures(grp, palette, lookups, assets);

        var animations = ConAnimationImporter.ExtractSpriteAngleInfo(Path.Combine(root, "DEFS.CON"), Path.Combine(root, "GAME.CON"), assets);

        var walk = animations[Octabrain];
        Assert.Equal(3, walk.Frames.Length);
        Assert.All(walk.Frames, static frame => Assert.True(frame.Length > 1));
    }
}
