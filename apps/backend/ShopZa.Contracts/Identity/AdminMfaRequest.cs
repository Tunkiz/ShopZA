using System.ComponentModel.DataAnnotations;

namespace ShopZa.Contracts.Identity;

public sealed record AdminMfaRequest([Required, StringLength(6, MinimumLength = 6)] string Code);
