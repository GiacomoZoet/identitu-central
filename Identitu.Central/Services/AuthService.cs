using Identitu.Central.Data;
using Microsoft.Extensions.Options;

namespace Identitu.Central.Services;

public class AuthService(AppDbContext db, IOptions<JwtConfig> jwt) { }
