namespace ArchGuard;

/// <summary>
/// Configuration for clean architecture layer dependency rules.
/// </summary>
public sealed class LayerRuleOptions
{
    private readonly Dictionary<string, string> _layers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _restrictions = new(StringComparer.Ordinal);

    /// <summary>Registers a named layer with its namespace prefix.</summary>
    public LayerRuleOptions Layer(string name, string namespacePrefix)
    {
        _layers[name] = namespacePrefix;
        return this;
    }

    /// <summary>Returns a layer builder for configuring outbound dependencies.</summary>
    public LayerBuilder Layer(string name) => new(this, name);

    internal IReadOnlyDictionary<string, string> Layers => _layers;
    internal IReadOnlyDictionary<string, HashSet<string>> Restrictions => _restrictions;

    internal void Validate()
    {
        if (_layers.Count == 0)
        {
            throw new InvalidOperationException("At least one layer must be registered with Layer(name, namespacePrefix).");
        }

        foreach (var sourceLayer in _restrictions.Keys)
        {
            if (!_layers.ContainsKey(sourceLayer))
            {
                throw new InvalidOperationException(
                    $"Layer '{sourceLayer}' is referenced in a dependency restriction but was not registered.");
            }
        }

        foreach (var (sourceLayer, forbiddenLayers) in _restrictions)
        {
            foreach (var forbiddenLayer in forbiddenLayers)
            {
                if (!_layers.ContainsKey(forbiddenLayer))
                {
                    throw new InvalidOperationException(
                        $"Layer '{sourceLayer}' may not depend on '{forbiddenLayer}' because that layer was not registered.");
                }
            }
        }
    }

    internal void AddRestriction(string sourceLayer, params string[] forbiddenLayers)
    {
        if (!_restrictions.TryGetValue(sourceLayer, out var set))
        {
            set = new HashSet<string>(StringComparer.Ordinal);
            _restrictions[sourceLayer] = set;
        }

        foreach (var layer in forbiddenLayers)
        {
            set.Add(layer);
        }
    }

    /// <summary>Fluent helper for layer dependency restrictions.</summary>
    public sealed class LayerBuilder
    {
        private readonly LayerRuleOptions _options;
        private readonly string _layerName;

        internal LayerBuilder(LayerRuleOptions options, string layerName)
        {
            _options = options;
            _layerName = layerName;
        }

        /// <summary>Prevents this layer from depending on the specified layers.</summary>
        public LayerRuleOptions MayNotDependOn(params string[] layerNames)
        {
            _options.AddRestriction(_layerName, layerNames);
            return _options;
        }
    }
}
