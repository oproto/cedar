// Stand-in for the Ulid NuGet type, so documentation can show a `Ulid` property. The generator maps it by type name
// (`Ulid` or `System.Ulid`) and has no package dependency on a Ulid library.
namespace System
{
    public readonly struct Ulid { }
}
