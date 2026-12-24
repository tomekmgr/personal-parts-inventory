namespace Ppi.Application;

/// <summary>The change clashes with data that another request just saved. Trying again can work.</summary>
public class ConflictException(string message, Exception? innerException = null) : Exception(message, innerException);
