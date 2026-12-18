namespace ShopZa.ArchitectureTests.Fixtures.Payments
{
    public interface IPayments;

    public sealed class Payment;
}

namespace ShopZa.ArchitectureTests.Fixtures.Shopping
{
    public sealed class InvalidDependency
    {
        public Payments.Payment? Payment { get; set; }
    }

    public sealed class AllowedDependency
    {
        public Payments.IPayments? Payments { get; set; }
    }
}
