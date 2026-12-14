namespace SharvayaPetPooja.Models.ViewModels
{
    public class BillingViewModel
    {
        public List<Category> Categories { get; set; } = new();
        public List<MenuItem> MenuItems { get; set; } = new();
        public List<RestaurantTable> Tables { get; set; } = new();
        public List<Order> OpenOrders { get; set; } = new();
    }
}
