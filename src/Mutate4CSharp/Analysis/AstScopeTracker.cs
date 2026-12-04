namespace Microsoft.Mutate4CSharp.Analysis;

using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.Mutate4CSharp.Model;

/// <summary>
/// Tracks both the DD1 manifest <see cref="MutationScope"/> hierarchy and the EDN
/// <see cref="AnalyzedForm"/> ownership during a single Roslyn syntax walk.
/// </summary>
public sealed class AstScopeTracker
{
    private readonly string _file;
    private readonly SyntaxTree _tree;
    private readonly MutationScopeFactory _scopeFactory;
    private readonly List<MutationScope> _scopes = [];
    private readonly List<AnalyzedForm> _forms = [];
    private readonly List<string> _namespaceNames = [];
    private readonly List<string> _typeNames = [];
    private readonly Stack<ScopeFrame> _openScopes = new();
    private readonly Stack<FormFrame> _openForms = new();
    private readonly Stack<EntryKind> _entries = new();
    private AnalyzedForm? _topLevelFallbackForm;

    /// <summary>
    /// Initializes a new instance of the <see cref="AstScopeTracker"/> class.
    /// </summary>
    /// <param name="file">The source file path, used for the <c>file:</c> fallback scope.</param>
    /// <param name="tree">The parsed syntax tree, used for line-number mapping.</param>
    public AstScopeTracker(string file, SyntaxTree tree)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(tree);
        _file = file;
        _tree = tree;
        _scopeFactory = new MutationScopeFactory(tree);
    }

    /// <summary>
    /// Gets the discovered scopes in first-seen (visit) order; the catalog sorts them by id.
    /// </summary>
    public IReadOnlyList<MutationScope> Scopes => _scopes;

    /// <summary>
    /// Gets the discovered EDN forms in declaration / claim order.
    /// </summary>
    public IReadOnlyList<AnalyzedForm> Forms => _forms;

    /// <summary>
    /// Gets a reference to the innermost currently-open scope, or the <c>file:</c> fallback when the walk
    /// is outside every declaration (for example, top-level statements).
    /// </summary>
    public ScopeRef CurrentScope => _openScopes.Count > 0
        ? ScopeRef.From(_openScopes.Peek().Scope)
        : new ScopeRef("file:" + Path.GetFileName(_file), "file", 1, FileEndLine());

    /// <summary>
    /// Enters the given node when it opens a namespace, DD1 scope, or EDN form frame.
    /// </summary>
    /// <param name="node">The node being visited.</param>
    /// <returns><see langword="true"/> when state was pushed and a matching <see cref="Exit"/> is due.</returns>
    public bool TryEnter(SyntaxNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node is BaseNamespaceDeclarationSyntax nsDecl)
        {
            _namespaceNames.Add(nsDecl.Name.ToString());
            _entries.Push(new EntryKind(PushedNamespace: true, PushedScope: false, PushedTypeName: false, PushedForm: false));
            return true;
        }

        if (Classify(node) is not { } classification)
        {
            return false;
        }

        bool pushedTypeName = classification.TypeName is not null;
        if (pushedTypeName)
        {
            _typeNames.Add(classification.TypeName!);
        }

        string id = BuildId(classification.Kind, classification.Detail, node);
        MutationScope scope = _scopeFactory.Create(id, classification.Kind, node);
        AddScope(scope);
        _openScopes.Push(new ScopeFrame(scope, pushedTypeName));

        bool pushedForm = TryCreateForm(node, scope, out FormFrame? formFrame);
        if (pushedForm)
        {
            _openForms.Push(formFrame!);
            if (formFrame!.Eager)
            {
                formFrame.Materialized = true;
                _forms.Add(formFrame.Form);
            }
        }

        _entries.Push(new EntryKind(PushedNamespace: false, PushedScope: true, PushedTypeName: pushedTypeName, PushedForm: pushedForm));
        return true;
    }

    /// <summary>
    /// Claims and returns the owning <see cref="AnalyzedForm"/> for a mutation site discovered at the
    /// current walk position, materializing lazy field/initializer forms on first use.
    /// </summary>
    /// <returns>The owning form.</returns>
    public AnalyzedForm ClaimCurrentForm()
    {
        if (_openForms.Count > 0)
        {
            FormFrame frame = _openForms.Peek();
            if (!frame.Materialized)
            {
                frame.Materialized = true;
                _forms.Add(frame.Form);
            }

            return frame.Form;
        }

        if (_topLevelFallbackForm is null)
        {
            string ns = CurrentTypeNamespace();
            MutationScope rootScope = _scopeFactory.Create("file:" + Path.GetFileName(_file), "file", _tree.GetRoot());
            _topLevelFallbackForm = new AnalyzedForm(
                "file:" + Path.GetFileName(_file) + "@0",
                ns,
                "defn-/<Main>$",
                "defn-",
                "<Main>$",
                1,
                FileEndLine(),
                rootScope.SemanticHash);
            _forms.Add(_topLevelFallbackForm);
        }

        return _topLevelFallbackForm;
    }

    /// <summary>
    /// Exits the state most recently entered by <see cref="TryEnter"/>, restoring enclosing scopes and forms.
    /// </summary>
    public void Exit()
    {
        EntryKind entry = _entries.Pop();
        if (entry.PushedForm)
        {
            _openForms.Pop();
        }

        if (entry.PushedScope)
        {
            ScopeFrame frame = _openScopes.Pop();
            if (frame.PushedTypeName)
            {
                _typeNames.RemoveAt(_typeNames.Count - 1);
            }
        }

        if (entry.PushedNamespace)
        {
            _namespaceNames.RemoveAt(_namespaceNames.Count - 1);
        }
    }

    private static string MethodLikeDetail(string name, int parameterCount) =>
        name + "(" + parameterCount.ToString(CultureInfo.InvariantCulture) + ")";

    private static string MethodDetail(MethodDeclarationSyntax method) =>
        MethodLikeDetail(method.Identifier.Text, method.ParameterList.Parameters.Count);

    private static string LocalFunctionDetail(LocalFunctionStatementSyntax localFunction) =>
        MethodLikeDetail(localFunction.Identifier.Text, localFunction.ParameterList.Parameters.Count);

    private static string ConstructorDetail(ConstructorDeclarationSyntax constructor) =>
        constructor.Modifiers.Any(SyntaxKind.StaticKeyword)
            ? "cctor(0)"
            : MethodLikeDetail("ctor", constructor.ParameterList.Parameters.Count);

    private static string OperatorDetail(OperatorDeclarationSyntax @operator) =>
        MethodLikeDetail("operator" + @operator.OperatorToken.Text, @operator.ParameterList.Parameters.Count);

    private static string ConversionDetail(ConversionOperatorDeclarationSyntax conversion) =>
        conversion.ImplicitOrExplicitKeyword.Text + " " + conversion.Type + "(1)";

    private static string IndexerDetail(IndexerDeclarationSyntax indexer) =>
        "this[](" + indexer.ParameterList.Parameters.Count.ToString(CultureInfo.InvariantCulture) + ")";

    private static Classification? AccessorClassification(AccessorDeclarationSyntax accessor)
    {
        // Per DD1, an accessor is a scope only when it has a body (a block or an expression body);
        // auto-property accessors (get; set; init;) are not scopes.
        if (accessor.Body is null && accessor.ExpressionBody is null)
        {
            return null;
        }

        string owner = accessor.Parent?.Parent switch
        {
            PropertyDeclarationSyntax property => property.Identifier.Text,
            IndexerDeclarationSyntax => "this[]",
            EventDeclarationSyntax @event => @event.Identifier.Text,
            _ => string.Empty,
        };
        return Classification.Member("accessor", owner + "." + accessor.Keyword.Text);
    }

    private static Classification? VariableClassification(VariableDeclaratorSyntax declarator)
    {
        // A VariableDeclarator is a field/event scope only when its parent chain is
        // VariableDeclarator -> VariableDeclaration -> FieldDeclaration/EventFieldDeclaration; local
        // declarators (locals, using/fixed statements) share the same node shape but are never scopes.
        if (declarator.Parent is not VariableDeclarationSyntax declaration)
        {
            return null;
        }

        return declaration.Parent switch
        {
            FieldDeclarationSyntax => Classification.Member("field", declarator.Identifier.Text),
            EventFieldDeclarationSyntax => Classification.Member("event", declarator.Identifier.Text),
            _ => null,
        };
    }

    private static bool IsMemberPublic(MemberDeclarationSyntax member, SyntaxTokenList modifiers)
    {
        bool isExplicitInterfaceImpl = member switch
        {
            MethodDeclarationSyntax method => method.ExplicitInterfaceSpecifier is not null,
            PropertyDeclarationSyntax property => property.ExplicitInterfaceSpecifier is not null,
            IndexerDeclarationSyntax indexer => indexer.ExplicitInterfaceSpecifier is not null,
            EventDeclarationSyntax evt => evt.ExplicitInterfaceSpecifier is not null,
            _ => false,
        };
        if (isExplicitInterfaceImpl)
        {
            return false;
        }

        if (modifiers.Any(SyntaxKind.PublicKeyword))
        {
            return true;
        }

        if (member.Parent is InterfaceDeclarationSyntax)
        {
            return !modifiers.Any(m =>
                m.IsKind(SyntaxKind.PrivateKeyword)
                || m.IsKind(SyntaxKind.ProtectedKeyword)
                || m.IsKind(SyntaxKind.InternalKeyword));
        }

        return false;
    }

    private static bool IsAccessorPublic(AccessorDeclarationSyntax accessor)
    {
        bool hasRestrictiveModifier = accessor.Modifiers.Any(m =>
            m.IsKind(SyntaxKind.PrivateKeyword)
            || m.IsKind(SyntaxKind.ProtectedKeyword)
            || m.IsKind(SyntaxKind.InternalKeyword));
        if (hasRestrictiveModifier)
        {
            return false;
        }

        return accessor.Parent?.Parent switch
        {
            PropertyDeclarationSyntax property => IsMemberPublic(property, property.Modifiers),
            IndexerDeclarationSyntax indexer => IsMemberPublic(indexer, indexer.Modifiers),
            EventDeclarationSyntax evt => IsMemberPublic(evt, evt.Modifiers),
            _ => false,
        };
    }

    private static string? AccessorClrName(AccessorDeclarationSyntax accessor)
    {
        string? prefix = accessor.Keyword.Kind() switch
        {
            SyntaxKind.GetKeyword => "get_",
            SyntaxKind.SetKeyword => "set_",
            SyntaxKind.InitKeyword => "set_",
            SyntaxKind.AddKeyword => "add_",
            SyntaxKind.RemoveKeyword => "remove_",
            _ => null,
        };
        if (prefix is null)
        {
            return null;
        }

        string? owner = accessor.Parent?.Parent switch
        {
            PropertyDeclarationSyntax property => property.Identifier.Text,
            IndexerDeclarationSyntax indexer => IndexerBaseName(indexer),
            EventDeclarationSyntax evt => evt.Identifier.Text,
            _ => null,
        };
        return owner is null ? null : prefix + owner;
    }

    private static string IndexerBaseName(IndexerDeclarationSyntax indexer)
    {
        foreach (AttributeListSyntax attributeList in indexer.AttributeLists)
        {
            foreach (AttributeSyntax attribute in attributeList.Attributes)
            {
                string attributeName = attribute.Name switch
                {
                    QualifiedNameSyntax qualified => qualified.Right.Identifier.Text,
                    SimpleNameSyntax simple => simple.Identifier.Text,
                    _ => attribute.Name.ToString(),
                };

                if (attributeName is not ("IndexerName" or "IndexerNameAttribute"))
                {
                    continue;
                }

                if (attribute.ArgumentList is { Arguments.Count: > 0 } argumentList
                    && argumentList.Arguments[0].Expression is LiteralExpressionSyntax literal
                    && literal.IsKind(SyntaxKind.StringLiteralExpression))
                {
                    return literal.Token.ValueText;
                }
            }
        }

        return "Item";
    }

    private static string OperatorClrName(OperatorDeclarationSyntax @operator)
    {
        int arity = @operator.ParameterList.Parameters.Count;
        bool isChecked = @operator.CheckedKeyword.IsKind(SyntaxKind.CheckedKeyword);
        return @operator.OperatorToken.Kind() switch
        {
            SyntaxKind.PlusToken => arity == 1
                ? "op_UnaryPlus"
                : (isChecked ? "op_CheckedAddition" : "op_Addition"),
            SyntaxKind.MinusToken => arity == 1
                ? (isChecked ? "op_CheckedUnaryNegation" : "op_UnaryNegation")
                : (isChecked ? "op_CheckedSubtraction" : "op_Subtraction"),
            SyntaxKind.AsteriskToken => isChecked ? "op_CheckedMultiply" : "op_Multiply",
            SyntaxKind.SlashToken => isChecked ? "op_CheckedDivision" : "op_Division",
            SyntaxKind.PercentToken => "op_Modulus",
            SyntaxKind.AmpersandToken => "op_BitwiseAnd",
            SyntaxKind.BarToken => "op_BitwiseOr",
            SyntaxKind.CaretToken => "op_ExclusiveOr",
            SyntaxKind.LessThanLessThanToken => "op_LeftShift",
            SyntaxKind.GreaterThanGreaterThanToken => "op_RightShift",
            SyntaxKind.GreaterThanGreaterThanGreaterThanToken => "op_UnsignedRightShift",
            SyntaxKind.EqualsEqualsToken => "op_Equality",
            SyntaxKind.ExclamationEqualsToken => "op_Inequality",
            SyntaxKind.LessThanToken => "op_LessThan",
            SyntaxKind.GreaterThanToken => "op_GreaterThan",
            SyntaxKind.LessThanEqualsToken => "op_LessThanOrEqual",
            SyntaxKind.GreaterThanEqualsToken => "op_GreaterThanOrEqual",
            SyntaxKind.ExclamationToken => "op_LogicalNot",
            SyntaxKind.TildeToken => "op_OnesComplement",
            SyntaxKind.PlusPlusToken => isChecked ? "op_CheckedIncrement" : "op_Increment",
            SyntaxKind.MinusMinusToken => isChecked ? "op_CheckedDecrement" : "op_Decrement",
            SyntaxKind.TrueKeyword => "op_True",
            SyntaxKind.FalseKeyword => "op_False",
            _ => @operator.OperatorToken.Text,
        };
    }

    private static string ConversionClrName(ConversionOperatorDeclarationSyntax conversion)
    {
        if (conversion.ImplicitOrExplicitKeyword.IsKind(SyntaxKind.ImplicitKeyword))
        {
            return "op_Implicit";
        }

        return conversion.CheckedKeyword.IsKind(SyntaxKind.CheckedKeyword)
            ? "op_CheckedExplicit"
            : "op_Explicit";
    }

    private static Classification? Classify(SyntaxNode node) => node switch
    {
        ClassDeclarationSyntax type => Classification.Type("class", type.Identifier.Text),
        StructDeclarationSyntax type => Classification.Type("struct", type.Identifier.Text),
        InterfaceDeclarationSyntax type => Classification.Type("interface", type.Identifier.Text),
        RecordDeclarationSyntax type => Classification.Type(
            type.IsKind(SyntaxKind.RecordStructDeclaration) ? "record-struct" : "record",
            type.Identifier.Text),
        EnumDeclarationSyntax type => Classification.Type("enum", type.Identifier.Text),
        DelegateDeclarationSyntax type => Classification.Type("delegate", type.Identifier.Text),
        MethodDeclarationSyntax method => Classification.Member("method", MethodDetail(method)),
        ConstructorDeclarationSyntax constructor => Classification.Member("constructor", ConstructorDetail(constructor)),
        DestructorDeclarationSyntax => Classification.Member("finalizer", "finalizer(0)"),
        OperatorDeclarationSyntax @operator => Classification.Member("operator", OperatorDetail(@operator)),
        ConversionOperatorDeclarationSyntax conversion => Classification.Member("conversion-operator", ConversionDetail(conversion)),
        LocalFunctionStatementSyntax localFunction => Classification.Member("local-function", LocalFunctionDetail(localFunction)),
        PropertyDeclarationSyntax property => Classification.Member("property", property.Identifier.Text),
        IndexerDeclarationSyntax indexer => Classification.Member("indexer", IndexerDetail(indexer)),
        EventDeclarationSyntax @event => Classification.Member("event", @event.Identifier.Text),
        EnumMemberDeclarationSyntax enumMember => Classification.Member("enum-member", enumMember.Identifier.Text),
        AccessorDeclarationSyntax accessor => AccessorClassification(accessor),
        VariableDeclaratorSyntax declarator => VariableClassification(declarator),
        _ => null,
    };

    private bool TryCreateForm(SyntaxNode node, MutationScope scope, out FormFrame? frame)
    {
        if (ClassifyForm(node) is not { } spec)
        {
            frame = null;
            return false;
        }

        string kind = spec.IsPublic ? "defn" : "defn-";
        string id = kind + "/" + spec.Name;
        string key = scope.Id + "@" + node.SpanStart.ToString(CultureInfo.InvariantCulture);
        AnalyzedForm form = new(
            key,
            CurrentTypeNamespace(),
            id,
            kind,
            spec.Name,
            scope.StartLine,
            scope.EndLine,
            scope.SemanticHash);
        frame = new FormFrame(form, spec.Eager);
        return true;
    }

    private static FormSpec? ClassifyForm(SyntaxNode node) => node switch
    {
        MethodDeclarationSyntax method when method.Body is not null || method.ExpressionBody is not null =>
            new(method.Identifier.Text, IsMemberPublic(method, method.Modifiers), true),
        ConstructorDeclarationSyntax ctor when ctor.Body is not null || ctor.ExpressionBody is not null =>
            new(ctor.Modifiers.Any(SyntaxKind.StaticKeyword) ? ".cctor" : ".ctor", IsMemberPublic(ctor, ctor.Modifiers), true),
        DestructorDeclarationSyntax dtor when dtor.Body is not null || dtor.ExpressionBody is not null =>
            new("Finalize", false, true),
        OperatorDeclarationSyntax op when op.Body is not null || op.ExpressionBody is not null =>
            new(OperatorClrName(op), IsMemberPublic(op, op.Modifiers), true),
        ConversionOperatorDeclarationSyntax conv when conv.Body is not null || conv.ExpressionBody is not null =>
            new(ConversionClrName(conv), IsMemberPublic(conv, conv.Modifiers), true),
        AccessorDeclarationSyntax accessor when AccessorClrName(accessor) is { } accName =>
            new(accName, IsAccessorPublic(accessor), true),
        PropertyDeclarationSyntax prop when prop.ExpressionBody is not null =>
            new("get_" + prop.Identifier.Text, IsMemberPublic(prop, prop.Modifiers), true),
        PropertyDeclarationSyntax prop when prop.Initializer is not null =>
            new(prop.Identifier.Text, IsMemberPublic(prop, prop.Modifiers), false),
        IndexerDeclarationSyntax indexer when indexer.ExpressionBody is not null =>
            new("get_" + IndexerBaseName(indexer), IsMemberPublic(indexer, indexer.Modifiers), true),
        VariableDeclaratorSyntax declarator when declarator.Parent?.Parent is FieldDeclarationSyntax field =>
            new(declarator.Identifier.Text, IsMemberPublic(field, field.Modifiers), false),
        VariableDeclaratorSyntax declarator when declarator.Parent?.Parent is EventFieldDeclarationSyntax eventField =>
            new(declarator.Identifier.Text, IsMemberPublic(eventField, eventField.Modifiers), false),
        EnumMemberDeclarationSyntax enumMember =>
            new(enumMember.Identifier.Text, true, false),
        TypeDeclarationSyntax type when type.ParameterList is not null =>
            new(".ctor", type.Modifiers.Any(SyntaxKind.PublicKeyword), false),
        _ => null,
    };

    private string CurrentTypeNamespace()
    {
        string ns = string.Join(".", _namespaceNames);
        string types = _typeNames.Count > 0 ? string.Join(".", _typeNames) : "Program";
        return ns.Length == 0 ? types : ns + "." + types;
    }

    private void AddScope(MutationScope scope)
    {
        if (!_scopes.Any(existing => existing.Id == scope.Id))
        {
            _scopes.Add(scope);
        }
    }

    private string BuildId(string kind, string detail, SyntaxNode node)
    {
        int startLine = _tree.GetLineSpan(node.Span).StartLinePosition.Line + 1;
        string prefix = string.Join(".", _typeNames);
        if (prefix.Length > 0)
        {
            prefix += "#";
        }

        return kind + ":" + prefix + detail + ":" + startLine.ToString(CultureInfo.InvariantCulture);
    }

    private int FileEndLine() =>
        _tree.GetLineSpan(_tree.GetRoot().FullSpan).EndLinePosition.Line + 1;

    private readonly record struct ScopeFrame(MutationScope Scope, bool PushedTypeName);

    private readonly record struct EntryKind(bool PushedNamespace, bool PushedScope, bool PushedTypeName, bool PushedForm);

    private sealed class FormFrame(AnalyzedForm form, bool eager)
    {
        public AnalyzedForm Form { get; } = form;

        public bool Eager { get; } = eager;

        public bool Materialized { get; set; }
    }

    private readonly record struct Classification(string Kind, string Detail, string? TypeName)
    {
        public static Classification Type(string kind, string name) => new(kind, name, name);

        public static Classification Member(string kind, string detail) => new(kind, detail, null);
    }

    private readonly record struct FormSpec(string Name, bool IsPublic, bool Eager);
}
