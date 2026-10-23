namespace HousingApp.Application.Common.Interfaces;

public sealed class MutationConflictException(string message, Exception innerException)
    : Exception(message, innerException);
