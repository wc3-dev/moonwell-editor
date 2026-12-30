namespace MoonwellEditor.Terrain;

/// <summary>What the page draws a map from in a graphics mode, as the map was after one of its changes.</summary>
/// <param name="Scene">The scene, its <see cref="Scene.Ground"/> still 0.</param>
/// <param name="Ground">The bytes of its ground (<see cref="GroundBytes"/>).</param>
/// <param name="Things">Its placed things, once they are written (<see cref="ThingTable.ToBytes"/>).</param>
internal sealed record Drawing(Scene Scene, byte[] Ground, Task<byte[]> Things);
