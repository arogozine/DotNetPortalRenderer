namespace SoftwareRendererModels.Map;

[Flags]
public enum MapSectorSettings
{
    None = 0,
    RotateCeiling = 1,
    RotateFloor = 2,
    SlopeCeiling = 4,
    SlopeFloor = 8
}

internal static class MapSectorSettingsExtensions
{
    extension(MapSectorSettings settings)
    {
        public bool Sloped => (settings & (MapSectorSettings.SlopeCeiling | MapSectorSettings.SlopeFloor)) != MapSectorSettings.None;
    }
}
