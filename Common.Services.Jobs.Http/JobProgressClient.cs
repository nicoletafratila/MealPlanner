using Common.Http;
using Common.Models;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;

namespace Common.Services.Jobs.Http
{
    public class JobProgressClient(IConfiguration configuration, ITokenProvider tokenProvider) : IJobProgressClient
    {
        private HubConnection? _connection;

        public event Action<JobStatusModel>? ProgressReceived;

        public async Task ConnectAsync(Guid jobId, string apiConfigName, CancellationToken cancellationToken = default)
        {
            var baseUrl = configuration[$"{apiConfigName}:BaseUrl"];

            _connection = new HubConnectionBuilder()
                .WithUrl($"{baseUrl?.TrimEnd('/')}/hubs/job-progress", options =>
                {
                    options.AccessTokenProvider = () => tokenProvider.GetTokenAsync();
                })
                .WithAutomaticReconnect()
                .Build();

            _connection.On<JobStatusModel>("ShareProgress", status => ProgressReceived?.Invoke(status));

            await _connection.StartAsync(cancellationToken);
            await _connection.InvokeAsync("JoinJobAsync", jobId, cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            GC.SuppressFinalize(this);
            if (_connection is not null)
                await _connection.DisposeAsync();
        }
    }
}
