using System;
using System.IO;
using System.Linq;
using NetArchTest.Rules;

// AOT smoke test for NetArchTest.eNhancedEdition.
//
// Goal: prove the library's documented AOT-safe surface (Tier 1 — type loading
// from a path, name/namespace/structural predicates) compiles cleanly with
// PublishAot=true + TreatWarningsAsErrors=true AND executes correctly against
// a real fixture assembly after NativeAOT publish.
//
// Methods that require unreferenced/dynamic code (dependency-search, slices,
// AreUsedByAny, etc.) are intentionally NOT exercised here — their
// [RequiresUnreferencedCode] / [RequiresDynamicCode] annotations would surface
// as IL2026 / IL3050 errors here, which is the contract.

string fixtureDir = AppContext.BaseDirectory;
string fixtureDll = Path.Combine(fixtureDir, "NetArchTest.AotSmoke.Fixture.dll");

if (!File.Exists(fixtureDll))
{
    Console.Error.WriteLine($"FAIL: fixture DLL not found at '{fixtureDll}'.");
    return 1;
}

var allTypes = Types.FromPath(fixtureDir).GetTypes().ToList();
if (allTypes.Count == 0)
{
    Console.Error.WriteLine("FAIL: Types.FromPath returned no types.");
    return 1;
}

// Passing rule: classes with suffix "Service" should live in the Services namespace.
var servicesRule = Types.FromPath(fixtureDir)
    .That()
    .AreClasses()
    .And().HaveNameEndingWith("Service")
    .Should()
    .ResideInNamespace("NetArchTest.AotSmoke.Fixture.Services")
    .GetResult();

if (!servicesRule.IsSuccessful)
{
    Console.Error.WriteLine("FAIL: 'Service-suffixed classes live in Services namespace' rule failed.");
    if (servicesRule.FailingTypes != null)
    {
        foreach (var t in servicesRule.FailingTypes)
        {
            Console.Error.WriteLine($"  - {t.FullName}");
        }
    }
    return 1;
}

// Sanity-check that rule evaluation isn't being short-circuited.
var shouldFail = Types.FromPath(fixtureDir)
    .That()
    .AreClasses()
    .Should()
    .HaveNameStartingWith("ZZZ_NoTypeStartsWithThis_")
    .GetResult();

if (shouldFail.IsSuccessful)
{
    Console.Error.WriteLine("FAIL: deliberately-failing sanity rule unexpectedly passed.");
    return 1;
}

Console.WriteLine($"OK: NetArchTest AOT smoke passed. Loaded {allTypes.Count} types; both rules evaluated as expected.");
return 0;
