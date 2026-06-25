namespace Identitu.Central.Services;

public enum OwnerLoginStatus { Success, InvalidCredentials, PasswordNotSet }

public class OwnerLoginResult
{
    public OwnerLoginStatus Status { get; init; }
    public string? Token { get; init; }

    public static readonly OwnerLoginResult InvalidCredentials =
        new() { Status = OwnerLoginStatus.InvalidCredentials };
    public static readonly OwnerLoginResult PasswordNotSet =
        new() { Status = OwnerLoginStatus.PasswordNotSet };
    public static OwnerLoginResult Success(string token) =>
        new() { Status = OwnerLoginStatus.Success, Token = token };
}
