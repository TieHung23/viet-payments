// Sample đủ luồng (tạo đơn → redirect → IPN) sẽ được thêm khi có gateway đầu tiên (MoMo).
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/", () => "VietPayments sample (unofficial). Work in progress.");

app.Run();
