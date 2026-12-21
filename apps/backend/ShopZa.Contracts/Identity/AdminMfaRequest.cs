using System.ComponentModel.DataAnnotations;

namespace ShopZa.Contracts.Identity;

public sealed record AdminMfaRequest([Required, StringLength(26, MinimumLength = 6)] string Code);
