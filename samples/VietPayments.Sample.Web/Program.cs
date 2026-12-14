// The full-flow sample (create order → redirect → IPN) will be added with the first gateway (MoMo).
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/", () => "VietPayments sample (unofficial). Work in progress.");

app.Run();
