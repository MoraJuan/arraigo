namespace Arraigo.Domain.Common;

/// <summary>Business rule violation. Messages are user-facing (Spanish).</summary>
public class DomainException(string message) : Exception(message);
