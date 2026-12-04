namespace Microsoft.Mutate4CSharp.Snapshot;

using Microsoft.Mutate4CSharp.Model;

/// <summary>
/// A form entry loaded from prior EDN snapshots for the analyzed source file.
/// </summary>
/// <param name="Namespace">The enclosing dotted type namespace.</param>
/// <param name="Form">The deserialized snapshot form record.</param>
public sealed record PriorSnapshotForm(string Namespace, SnapshotForm Form);

/// <summary>
/// The per-form differential classification of current analyzed forms against prior snapshot history.
/// Form keys are the unique per-declaration <see cref="AnalyzedForm.Key"/> values.
/// </summary>
/// <param name="UnchangedFormKeys">Forms whose <c>(namespace, id, hash)</c> matched a prior form.</param>
/// <param name="ModifiedFormKeys">Forms that reused a leftover prior <c>(namespace, id)</c> after hash matching.</param>
/// <param name="NewFormKeys">Forms with no remaining prior match (including newly added overloads).</param>
public sealed record FormChangeSets(
    IReadOnlySet<string> UnchangedFormKeys,
    IReadOnlySet<string> ModifiedFormKeys,
    IReadOnlySet<string> NewFormKeys);

/// <summary>
/// The prior differential state loaded from <c>.metrics/mutate/*.edn</c> for a single analyzed
/// source file.
/// </summary>
public sealed class SnapshotHistory
{
    private readonly IReadOnlyList<PriorSnapshotForm> _forms;
    private readonly IReadOnlyDictionary<string, string> _outcomes;
    private readonly Dictionary<(string Namespace, string FormId, string Hash), int> _priorHashCounts;

    /// <summary>
    /// Initializes a new instance of the <see cref="SnapshotHistory"/> class.
    /// </summary>
    /// <param name="forms">The prior forms belonging to the target file.</param>
    /// <param name="outcomes">The prior outcome records belonging to the target file.</param>
    public SnapshotHistory(
        IReadOnlyList<PriorSnapshotForm> forms,
        IReadOnlyDictionary<string, string> outcomes)
    {
        ArgumentNullException.ThrowIfNull(forms);
        ArgumentNullException.ThrowIfNull(outcomes);
        _forms = forms;
        _outcomes = outcomes;
        _priorHashCounts = [];
        foreach (PriorSnapshotForm entry in forms)
        {
            var key = (entry.Namespace, entry.Form.Id, entry.Form.Hash);
            _priorHashCounts[key] = _priorHashCounts.GetValueOrDefault(key) + 1;
        }
    }

    /// <summary>
    /// Gets an empty snapshot history.
    /// </summary>
    public static SnapshotHistory Empty { get; } =
        new([], new Dictionary<string, string>(StringComparer.Ordinal));

    /// <summary>
    /// Gets a value indicating whether any prior snapshot state existed for the analyzed file.
    /// </summary>
    public bool Exists => _forms.Count > 0 || _outcomes.Count > 0;

    /// <summary>
    /// Gets the prior forms recorded for the analyzed file.
    /// </summary>
    public IReadOnlyList<PriorSnapshotForm> Forms => _forms;

    /// <summary>
    /// Gets the prior site outcomes recorded for the analyzed file.
    /// </summary>
    public IReadOnlyDictionary<string, string> Outcomes => _outcomes;

    /// <summary>
    /// Returns <see langword="true"/> when a prior form existed with the exact namespace, id, and hash.
    /// </summary>
    /// <param name="namespace">The form's enclosing type namespace.</param>
    /// <param name="formId">The EDN form identifier.</param>
    /// <param name="hash">The current form hash.</param>
    /// <returns><see langword="true"/> if an unchanged form matches.</returns>
    public bool IsUnchangedForm(string @namespace, string formId, string hash)
    {
        ArgumentNullException.ThrowIfNull(@namespace);
        ArgumentNullException.ThrowIfNull(formId);
        ArgumentNullException.ThrowIfNull(hash);
        return _priorHashCounts.GetValueOrDefault((@namespace, formId, hash)) > 0;
    }

    /// <summary>
    /// Classifies each current form as unchanged, modified, or new using multiset matching so
    /// overloaded members that share an EDN <c>:id</c> are distinguished by hash: an unchanged
    /// overload consumes its prior <c>(namespace, id, hash)</c> entry first; only leftover prior
    /// <c>(namespace, id)</c> counts classify a remaining current form as modified; anything else
    /// is new (including a newly added overload of an existing name).
    /// </summary>
    /// <param name="currentForms">The forms currently analyzed in the file.</param>
    /// <returns>The form-key partitions for differential selection.</returns>
    public FormChangeSets ClassifyForms(IReadOnlyList<AnalyzedForm> currentForms)
    {
        ArgumentNullException.ThrowIfNull(currentForms);

        Dictionary<(string Namespace, string FormId, string Hash), int> priorByHash = new(_priorHashCounts);
        Dictionary<(string Namespace, string FormId), int> priorById = [];
        foreach (PriorSnapshotForm entry in _forms)
        {
            var idKey = (entry.Namespace, entry.Form.Id);
            priorById[idKey] = priorById.GetValueOrDefault(idKey) + 1;
        }

        HashSet<string> unchanged = new(StringComparer.Ordinal);
        HashSet<string> modified = new(StringComparer.Ordinal);
        HashSet<string> @new = new(StringComparer.Ordinal);
        List<AnalyzedForm> remaining = [];

        foreach (AnalyzedForm form in currentForms)
        {
            var hashKey = (form.Namespace, form.Id, form.Hash);
            if (priorByHash.GetValueOrDefault(hashKey) > 0)
            {
                priorByHash[hashKey]--;
                priorById[(form.Namespace, form.Id)]--;
                unchanged.Add(form.Key);
            }
            else
            {
                remaining.Add(form);
            }
        }

        foreach (AnalyzedForm form in remaining)
        {
            var idKey = (form.Namespace, form.Id);
            if (priorById.GetValueOrDefault(idKey) > 0)
            {
                priorById[idKey]--;
                modified.Add(form.Key);
            }
            else
            {
                @new.Add(form.Key);
            }
        }

        return new FormChangeSets(unchanged, modified, @new);
    }

    /// <summary>
    /// Returns the prior recorded outcome (<c>killed</c> or <c>survived</c>) for a site identity,
    /// or <see langword="null"/> when none exists.
    /// </summary>
    /// <param name="siteId">The serialized site identity key.</param>
    /// <returns>The recorded outcome, or <see langword="null"/>.</returns>
    public string? OutcomeOf(string siteId)
    {
        ArgumentNullException.ThrowIfNull(siteId);
        return _outcomes.TryGetValue(siteId, out string? status) ? status : null;
    }

    /// <summary>
    /// Returns <see langword="true"/> when any prior form for this file is absent or changed
    /// relative to <paramref name="currentForms"/>.
    /// </summary>
    /// <param name="currentForms">The forms currently analyzed in the file.</param>
    /// <returns><see langword="true"/> when at least one prior form was removed or replaced.</returns>
    public bool HasRemovedFormRelativeTo(IReadOnlyList<AnalyzedForm> currentForms)
    {
        ArgumentNullException.ThrowIfNull(currentForms);
        Dictionary<(string Namespace, string Id, string Hash), int> currentCounts = [];
        foreach (AnalyzedForm form in currentForms)
        {
            var key = (form.Namespace, form.Id, form.Hash);
            currentCounts[key] = currentCounts.GetValueOrDefault(key) + 1;
        }

        Dictionary<(string Namespace, string Id, string Hash), int> priorCounts = [];
        foreach (PriorSnapshotForm prior in _forms)
        {
            var key = (prior.Namespace, prior.Form.Id, prior.Form.Hash);
            priorCounts[key] = priorCounts.GetValueOrDefault(key) + 1;
        }

        foreach (KeyValuePair<(string Namespace, string Id, string Hash), int> entry in priorCounts)
        {
            if (currentCounts.GetValueOrDefault(entry.Key) < entry.Value)
            {
                return true;
            }
        }

        return false;
    }
}
