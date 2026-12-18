namespace RandomForeseer.Runtime;

/// <summary>Prediction cannot continue. Discard all partial state and results.</summary>
internal sealed class RuntimePredictionUnsupportedException(string message) : NotSupportedException(message);
