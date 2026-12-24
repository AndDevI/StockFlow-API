using System.Net.Http.Json;
using System.Net.Mime;
using System.Text;

namespace StockFlow.IntegrationTests.Support;

internal sealed class StockFlowClient(HttpClient http)
{
    private const string Prefix = "/api/v1";

    private int _products;
    private int _customers;

    public Task<ApiResponse> GetAsync(string path) => SendAsync(HttpMethod.Get, path);

    public Task<ApiResponse> GetRootAsync(string path) => SendAsync(new HttpRequestMessage(HttpMethod.Get, path));

    public Task<ApiResponse> PostAsync(string path, object? body = null) => SendAsync(HttpMethod.Post, path, body);

    public Task<ApiResponse> PutAsync(string path, object body) => SendAsync(HttpMethod.Put, path, body);

    public Task<ApiResponse> PatchAsync(string path, object body) => SendAsync(HttpMethod.Patch, path, body);

    public Task<ApiResponse> SendAsync(HttpMethod method, string path, object? body = null) =>
        SendAsync(new HttpRequestMessage(method, Prefix + path) { Content = ToContent(body) });

    public async Task<ApiResponse> SendAsync(HttpRequestMessage request)
    {
        using (request)
        {
            using var response = await http.SendAsync(request);

            return await ApiResponse.ReadAsync(response);
        }
    }

    public async Task<T> GetOkAsync<T>(string path)
        where T : notnull => (await GetAsync(path)).ReadOk<T>();

    public async Task<ProductBody> CreateProductAsync(
        string? sku = null,
        string name = "Notebook",
        string? description = "Notebook para uso administrativo",
        decimal unitPrice = 10.00m,
        int stock = 0,
        bool isActive = true)
    {
        var body = new { sku = sku ?? $"SKU-{++_products}", name, description, unitPrice };
        var product = (await PostAsync("/products", body)).ReadCreated<ProductBody>();

        if (stock > 0)
        {
            await AddStockAsync(product.Id, stock);
        }

        if (!isActive)
        {
            await ChangeProductStatusAsync(product.Id, false);
        }

        return await GetProductAsync(product.Id);
    }

    public Task<ProductBody> GetProductAsync(long id) => GetOkAsync<ProductBody>($"/products/{id}");

    public async Task<ProductBody> ChangeProductStatusAsync(long id, bool isActive) =>
        (await PatchAsync($"/products/{id}/status", new { isActive })).ReadOk<ProductBody>();

    public async Task<ProductBody> ChangePriceAsync(ProductBody product, decimal unitPrice) =>
        (await PutAsync($"/products/{product.Id}", new { product.Sku, product.Name, product.Description, unitPrice }))
            .ReadOk<ProductBody>();

    public async Task<CustomerBody> CreateCustomerAsync(
        string? email = null,
        string name = "Cliente Fictício",
        bool isActive = true)
    {
        var body = new { name, email = email ?? $"cliente{++_customers}@example.com" };
        var customer = (await PostAsync("/customers", body)).ReadCreated<CustomerBody>();

        return isActive ? customer : await ChangeCustomerStatusAsync(customer.Id, false);
    }

    public Task<CustomerBody> GetCustomerAsync(long id) => GetOkAsync<CustomerBody>($"/customers/{id}");

    public async Task<CustomerBody> ChangeCustomerStatusAsync(long id, bool isActive) =>
        (await PatchAsync($"/customers/{id}/status", new { isActive })).ReadOk<CustomerBody>();

    public Task<ApiResponse> PostOrderAsync(long customerId, params (long ProductId, int Quantity)[] items) =>
        PostAsync("/orders", new { customerId, items = items.Select(item => new { item.ProductId, item.Quantity }) });

    public async Task<OrderBody> CreateOrderAsync(long customerId, params (long ProductId, int Quantity)[] items) =>
        (await PostOrderAsync(customerId, items)).ReadCreated<OrderBody>();

    public async Task<OrderBody> CreateConfirmedOrderAsync(
        long customerId,
        params (long ProductId, int Quantity)[] items)
    {
        var order = await CreateOrderAsync(customerId, items);

        return (await ConfirmAsync(order.Id)).ReadOk<OrderBody>();
    }

    public Task<OrderBody> GetOrderAsync(long id) => GetOkAsync<OrderBody>($"/orders/{id}");

    public Task<ApiResponse> ConfirmAsync(object orderId) => PostAsync($"/orders/{orderId}/confirm");

    public Task<ApiResponse> CancelAsync(object orderId) => PostAsync($"/orders/{orderId}/cancel");

    public Task<ApiResponse> MoveStockAsync(long productId, string type, int quantity, string reason = "Ajuste") =>
        PostAsync("/stock/movements", new { productId, type, quantity, reason });

    public async Task<MovementBody> AddStockAsync(long productId, int quantity) =>
        (await MoveStockAsync(productId, "manualIn", quantity, "Estoque inicial")).ReadCreated<MovementBody>();

    private static HttpContent? ToContent(object? body) =>
        body switch
        {
            null => null,
            HttpContent content => content,
            string json => new StringContent(json, Encoding.UTF8, MediaTypeNames.Application.Json),
            _ => JsonContent.Create(body)
        };
}
