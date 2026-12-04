namespace Microsoft.Mutate4CSharp.Tests;

using Microsoft.Mutate4CSharp.Analysis;
using Microsoft.Mutate4CSharp.Model;

/// <summary>
/// Unit tests verifying Task 4.2 scope-to-form mapping and CLR form naming: <c>defn/</c> vs
/// <c>defn-/</c> visibility, dotted enclosing type namespaces with generic arity stripped, CLR
/// constructor/finalizer/accessor/indexer/operator/conversion names, lambda and local-function
/// folding, field/event-field initializer forms, and forms without sites.
/// </summary>
public sealed class ScopeFormMappingTests : IDisposable
{
    private readonly string _tempDir;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScopeFormMappingTests"/> class.
    /// </summary>
    public ScopeFormMappingTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "m4cs-forms-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    /// <summary>
    /// Deletes the temporary directory.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Public vs private/internal/protected methods produce <c>defn/&lt;Name&gt;</c> and
    /// <c>defn-/&lt;Name&gt;</c> forms, including methods with zero mutation sites.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void MapsVisibilityKindsAndZeroSiteMethods()
    {
        string source =
            """
            namespace Demo;

            public class Widget
            {
                public int Check(int x) => x > 0 ? 1 : 0;
                private int Helper() => 1;
                protected void Hook() { }
                internal void Touch() { }
            }
            """;

        SourceAnalysis analysis = Analyze("Widget.cs", source);

        analysis.Forms.Should().HaveCount(4);
        analysis.Forms.Select(f => (f.Namespace, f.Id, f.Kind, f.Name))
            .Should().Equal(
            [
                ("Demo.Widget", "defn/Check", "defn", "Check"),
                ("Demo.Widget", "defn-/Helper", "defn-", "Helper"),
                ("Demo.Widget", "defn-/Hook", "defn-", "Hook"),
                ("Demo.Widget", "defn-/Touch", "defn-", "Touch"),
            ]);
    }

    /// <summary>
    /// Constructors, static constructors, finalizers, operators, conversions, accessors, and indexers
    /// (including <c>[IndexerName]</c>) follow CLR member naming matching <c>crap4csharp</c>.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void MapsClrMemberNamesAcrossDeclarationKinds()
    {
        string source =
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace Demo;

            public class Rich
            {
                private int _v;

                static Rich() { }
                public Rich(int v) { _v = v; }
                ~Rich() { }

                public int Value
                {
                    get { return _v; }
                    private set { _v = value; }
                }

                public int ArrowProp => _v + 1;

                public int this[int index]
                {
                    get => _v + index;
                    init => _v = value;
                }

                public event EventHandler? Changed
                {
                    add { }
                    remove { }
                }

                public static Rich operator +(Rich a) => a;
                public static Rich operator +(Rich a, Rich b) => a;
                public static bool operator ==(Rich a, Rich b) => true;
                public static bool operator !=(Rich a, Rich b) => false;
                public static implicit operator int(Rich r) => r._v;
                public static explicit operator string(Rich r) => "";
            }

            public class RenamedIndexer
            {
                [IndexerName("Bytes")]
                public byte this[int i] => 0;
            }
            """;

        SourceAnalysis analysis = Analyze("Rich.cs", source);

        analysis.Forms.Where(f => f.Namespace == "Demo.Rich")
            .Select(f => f.Id)
            .Should().Equal(
            [
                "defn-/.cctor",
                "defn/.ctor",
                "defn-/Finalize",
                "defn/get_Value",
                "defn-/set_Value",
                "defn/get_ArrowProp",
                "defn/get_Item",
                "defn/set_Item",
                "defn/add_Changed",
                "defn/remove_Changed",
                "defn/op_UnaryPlus",
                "defn/op_Addition",
                "defn/op_Equality",
                "defn/op_Inequality",
                "defn/op_Implicit",
                "defn/op_Explicit",
            ]);

        analysis.Forms.Single(f => f.Namespace == "Demo.RenamedIndexer")
            .Id.Should().Be("defn/get_Bytes");
    }

    /// <summary>
    /// Generic type arity is stripped in <c>:namespace</c>, nested types join with <c>.</c>, and
    /// global-namespace types omit any leading dot.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void StripsGenericArityAndPreservesGlobalNamespace()
    {
        string source =
            """
            namespace Demo.Models
            {
                public class Outer<T>
                {
                    public class Inner<U>
                    {
                        public int Echo() => 1;
                    }
                }
            }

            public static class GlobalUtil
            {
                public static int Clamp() => 0;
            }
            """;

        SourceAnalysis analysis = Analyze("Generics.cs", source);

        analysis.Forms.Select(f => (f.Namespace, f.Id)).Should().Equal(
        [
            ("Demo.Models.Outer.Inner", "defn/Echo"),
            ("GlobalUtil", "defn/Clamp"),
        ]);
    }

    /// <summary>
    /// Lambdas and local functions fold into their enclosing member form and do not emit separate
    /// forms, while field and event-field initializers emit forms only when they contain sites.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void FoldsLambdasAndLocalFunctionsAndEmitsSiteBearingFieldsOnly()
    {
        string source =
            """
            using System;

            namespace Demo;

            public class Folding
            {
                private readonly int _plain = 42;
                private readonly int _mutable = 1;
                private event Func<int, bool> _ev = x => x == 0;

                public int Compute(int n)
                {
                    int Local(int v) => v + 1;
                    Func<int, bool> fn = x => x > 0;
                    return fn(Local(n)) ? 1 : 0;
                }
            }
            """;

        SourceAnalysis analysis = Analyze("Folding.cs", source);

        analysis.Forms.Select(f => (f.Id, f.Kind, f.Name)).Should().Equal(
        [
            ("defn-/_mutable", "defn-", "_mutable"),
            ("defn-/_ev", "defn-", "_ev"),
            ("defn/Compute", "defn", "Compute"),
        ]);

        analysis.Forms.Should().NotContain(f => f.Name == "_plain");
        analysis.Forms.Should().NotContain(f => f.Name == "Local");

        AnalyzedForm computeForm = analysis.Forms.Single(f => f.Name == "Compute");
        analysis.Sites.Where(s => s.FormKey == computeForm.Key).Should().HaveCount(6);
    }

    /// <summary>
    /// All member names produced across the copied shared contract fixture match the expected
    /// CRAP/mutate CLR member names.
    /// </summary>
    [Fact]
    [Trait("type", "UnitTests")]
    public void FixtureMemberNamesMatchExpectedCrapAndMutateNames()
    {
        string fixtureRoot = LocateFixtureRoot();
        MutationCatalog catalog = new();

        SourceAnalysis order = catalog.Analyze(Path.Combine(fixtureRoot, "src", "Sample", "Models", "Order.cs"));
        order.Forms.Select(f => (f.Namespace, f.Id)).Should().Equal(
        [
            ("Demo.Models.Order", "defn/Add"),
            ("Demo.Models.Order", "defn/Add"),
            ("Demo.Models.Order", "defn/get_Total"),
            ("Demo.Models.Order", "defn/IsLarge"),
            ("Demo.Models.Order", "defn/Unused"),
            ("Demo.Models.Order.Line", "defn/Describe"),
        ]);

        SourceAnalysis box = catalog.Analyze(Path.Combine(fixtureRoot, "src", "Sample", "Models", "Box.cs"));
        box.Forms.Select(f => (f.Namespace, f.Id)).Should().Equal(
        [
            ("Demo.Models.Box", "defn/Set"),
            ("Demo.Models.Box", "defn/Get"),
            ("Demo.Models.Outer.Inner", "defn/Echo"),
        ]);

        SourceAnalysis util = catalog.Analyze(Path.Combine(fixtureRoot, "src", "Sample", "Util.cs"));
        util.Forms.Select(f => (f.Namespace, f.Id)).Should().Equal([("Util", "defn/Clamp")]);
    }

    private static string LocateFixtureRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "Fixtures", "csharp-sample");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate Fixtures/csharp-sample.");
    }

    private SourceAnalysis Analyze(string fileName, string source)
    {
        string path = Path.Combine(_tempDir, fileName);
        File.WriteAllText(path, source);
        return new MutationCatalog().Analyze(path);
    }
}
