
using VerticalLiftWorker;
using VerticalLiftWorker.Schedular;
using VerticalLiftWorker.Services;

var builder = Host.CreateApplicationBuilder(args);

GlobalData.Initialize(builder.Configuration);

// Register Loading service
builder.Services.AddSingleton<Loading>();

// Register custom TaskScheduler
builder.Services.AddSingleton<VerticalLiftWorker.Schedular.TaskScheduler>(serviceProvider =>
{
    var loading = serviceProvider.GetRequiredService<Loading>();

    return new VerticalLiftWorker.Schedular.TaskScheduler(
        GlobalData.ConnectionString,
        loading
    );
});

// Register Background Service
builder.Services.AddHostedService<BackgorundProcess>();

var host = builder.Build();

host.Run();
