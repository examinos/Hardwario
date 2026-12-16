namespace INA219;

/// <summary>Provides INA219 register and address context while preserving the transport failure.</summary>
public sealed class Ina219CommunicationException : IOException
{
    public Ina219CommunicationException(
        byte address,
        Ina219Register register,
        string operation,
        Exception innerException)
        : base($"INA219 at 0x{address:X2} failed to {operation} register 0x{(byte)register:X2}.", innerException)
    {
        Address = address;
        Register = register;
        Operation = operation;
    }

    /// <summary>The 7-bit INA219 address.</summary>
    public byte Address { get; }

    /// <summary>The register involved in the failed operation.</summary>
    public Ina219Register Register { get; }

    /// <summary>The register operation that failed.</summary>
    public string Operation { get; }
}
