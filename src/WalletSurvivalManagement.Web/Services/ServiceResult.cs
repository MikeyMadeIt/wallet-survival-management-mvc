namespace WalletSurvivalManagement.Web.Services;

public sealed record ServiceResult<T>(
    bool IsSuccess,
    string Message,
    T? Data,
    IReadOnlyList<string> ValidationErrors)
{
    public static ServiceResult<T> Success(T data, string message = "Operation completed successfully.") =>
        new(true, message, data, Array.Empty<string>());

    public static ServiceResult<T> Failure(string message, params string[] validationErrors) =>
        new(false, message, default, validationErrors);
}
