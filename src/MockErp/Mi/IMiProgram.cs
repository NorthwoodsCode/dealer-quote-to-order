namespace DealerQuoteToOrder.MockErp.Mi;

/// <summary>Runs one transaction against its input.</summary>
/// <param name="input">The query inputs.</param>
public delegate MiResult MiTransaction(MiInput input);

/// <summary>
/// One MI program. Register an implementation with <see cref="MiProgramRegistration.AddMiProgram{TProgram}"/>
/// and the execute endpoint resolves it by <see cref="Name"/>; nothing else needs to change.
/// </summary>
public interface IMiProgram
{
    /// <summary>Case-sensitive program name, such as <c>OIS100MI</c>.</summary>
    public string Name { get; }

    /// <summary>Returns the transaction with this case-sensitive name, or null when the program has none.</summary>
    public MiTransaction? Find(string transaction);
}
