namespace NetArchTest.AotSmoke.Fixture.Services
{
    public class GreetingService
    {
        public string Greet(string name) => $"Hello, {name}!";
    }

    public class CounterService
    {
        private int _count;
        public int Increment() => ++_count;
    }
}

namespace NetArchTest.AotSmoke.Fixture.Models
{
    public class Customer
    {
        public string? Name { get; set; }
    }

    public class Order
    {
        public int Id { get; set; }
    }
}
