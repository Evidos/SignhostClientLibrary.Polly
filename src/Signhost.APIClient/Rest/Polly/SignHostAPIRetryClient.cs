using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Polly;
using Signhost.APIClient.Rest.DataObjects;
using Signhost.APIClient.Rest.ErrorHandling;

namespace Signhost.APIClient.Rest.Polly;

/// <summary>
/// Implements the <see cref="ISignhostApiClient"/> interface which provides
/// a signhost api client implementation.
/// </summary>
public class SignhostApiRetryClient
	: ISignhostApiClient
	, IDisposable
{
	private readonly SignhostApiClient client;
	private readonly AsyncPolicy retryPolicy;

	/// <summary>
	/// Initializes a new instance of the <see cref="SignhostApiRetryClient"/> class.
	/// This client has a built-in retry mechanism.
	/// Set your usertoken and APPKey by creating a <see cref="SignhostApiClientSettings"/>.
	/// </summary>
	/// <param name="settings"><see cref="SignhostApiClientSettings"/>.</param>
	/// <param name="policy">An <see cref="AsyncPolicy"/> to use instead of the default.</param>
	public SignhostApiRetryClient(
		ISignhostApiClientSettings settings,
		AsyncPolicy? policy = null)
		: this(settings, new HttpClient(), policy)
	{
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="SignhostApiRetryClient"/> class.
	/// This client has a built-in retry mechanism.
	/// Set your usertoken and APPKey by creating a <see cref="SignhostApiClientSettings"/>.
	/// </summary>
	/// <param name="settings"><see cref="SignhostApiClientSettings"/>.</param>
	/// <param name="httpClient"><see cref="HttpClient"/> to use for all http calls.</param>
	/// <param name="policy">An <see cref="AsyncPolicy"/> to use instead of the default.</param>
	public SignhostApiRetryClient(
		ISignhostApiClientSettings settings,
		HttpClient httpClient,
		AsyncPolicy? policy = null)
	{
		client = new SignhostApiClient(settings, httpClient);

		if (policy is null) {
			retryPolicy = GetDefaultPolicy();
		}
		else {
			retryPolicy = policy;
		}
	}

	/// <summary>
	/// Gets or sets the longest <c>Retry-After</c> the default policy waits for.
	/// A conflict asking for a longer wait is thrown without retrying.
	/// A custom policy ignores this value.
	/// </summary>
	public TimeSpan MaxRetryAfter { get; set; } = TimeSpan.FromSeconds(30);

	/// <inheritdoc />
	public async Task<Transaction> CreateTransactionAsync(
		CreateTransactionRequest request,
		CancellationToken cancellationToken = default)
	{
		return await retryPolicy.ExecuteAsync(
			ct => client.CreateTransactionAsync(request, ct),
			cancellationToken);
	}

	/// <inheritdoc />
	public async Task AddOrReplaceFileMetaToTransactionAsync(
		FileMeta fileMeta,
		string transactionId,
		string fileId,
		CancellationToken cancellationToken = default)
	{
		await retryPolicy.ExecuteAsync(
			ct => client.AddOrReplaceFileMetaToTransactionAsync(
				fileMeta,
				transactionId,
				fileId,
				ct),
			cancellationToken);
	}

	/// <inheritdoc />
	public async Task AddOrReplaceFileToTransactionAsync(
		Stream fileStream,
		string transactionId,
		string fileId,
		FileUploadOptions? uploadOptions,
		CancellationToken cancellationToken = default)
	{
		await retryPolicy.ExecuteAsync(
			ct => client.AddOrReplaceFileToTransactionAsync(
				fileStream,
				transactionId,
				fileId,
				uploadOptions,
				ct),
			cancellationToken);
	}

	/// <inheritdoc />
	public async Task AddOrReplaceFileToTransactionAsync(
		string filePath,
		string transactionId,
		string fileId,
		FileUploadOptions? uploadOptions,
		CancellationToken cancellationToken = default)
	{
		await retryPolicy.ExecuteAsync(
			ct => client.AddOrReplaceFileToTransactionAsync(
				filePath,
				transactionId,
				fileId,
				uploadOptions,
				ct),
			cancellationToken);
	}

	/// <inheritdoc />
	public async Task DeleteTransactionAsync(
		string transactionId,
		DeleteTransactionOptions? options = null,
		CancellationToken cancellationToken = default)
	{
		await retryPolicy.ExecuteAsync(
			ct => client.DeleteTransactionAsync(transactionId, options, ct),
			cancellationToken);
	}

	/// <inheritdoc />
	public async Task<Stream> GetDocumentAsync(
		string transactionId,
		string fileId,
		CancellationToken cancellationToken = default)
	{
		return await retryPolicy.ExecuteAsync(
			ct => client.GetDocumentAsync(transactionId, fileId, ct),
			cancellationToken);
	}

	/// <inheritdoc />
	public async Task<Stream> GetReceiptAsync(
		string transactionId,
		CancellationToken cancellationToken = default)
	{
		return await retryPolicy.ExecuteAsync(
			ct => client.GetReceiptAsync(transactionId, ct),
			cancellationToken);
	}

	/// <inheritdoc />
	public async Task<Transaction> GetTransactionAsync(
		string transactionId,
		CancellationToken cancellationToken = default)
	{
		return await retryPolicy.ExecuteAsync(
			ct => client.GetTransactionAsync(transactionId, ct),
			cancellationToken);
	}

	/// <inheritdoc />
	public async Task<ApiResponse<Transaction>> GetTransactionResponseAsync(
		string transactionId,
		CancellationToken cancellationToken = default)
	{
		return await retryPolicy.ExecuteAsync(
			ct => client.GetTransactionResponseAsync(transactionId, ct),
			cancellationToken);
	}

	/// <inheritdoc />
	public async Task StartTransactionAsync(
		string transactionId,
		CancellationToken cancellationToken = default)
	{
		await retryPolicy.ExecuteAsync(
			ct => client.StartTransactionAsync(transactionId, ct),
			cancellationToken);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		Dispose(true);
		GC.SuppressFinalize(this);
	}

	/// <summary>
	/// Disposes the instance.
	/// </summary>
	/// <param name="disposing">Is <see cref="Dispose"/> callled.</param>
	protected virtual void Dispose(bool disposing)
	{
		if (disposing) {
			client?.Dispose();
		}
	}

	private static TimeSpan GetRetryDelay(int retryAttempt, Exception exception)
	{
		if (exception is ConflictException { RetryAfter: { } retryAfter }) {
			TimeSpan delay = retryAfter - DateTimeOffset.Now;
			return delay > TimeSpan.Zero ? delay : TimeSpan.Zero;
		}

		return TimeSpan.FromMilliseconds(Math.Pow(10, retryAttempt));
	}

	private AsyncPolicy GetDefaultPolicy()
	{
		return Policy
			.Handle<SignhostRestApiClientException>(ex =>
				ex is not BadAuthorizationException &&
				ex is not BadRequestException &&
				ex is not NotFoundException &&
				!AsksToWaitTooLong(ex))

			// When an HttpClient times out it doesn't throw a TimeoutException like you'd expect.
			// Instead it throws a TaskCanceledException, that's why we check the cancellation token.
			.Or<TaskCanceledException>(ex => !ex.CancellationToken.IsCancellationRequested)
			.WaitAndRetryAsync(
				3,
				(retryAttempt, exception, _) => GetRetryDelay(retryAttempt, exception),
				(_, _, _, _) => Task.CompletedTask);
	}

	private bool AsksToWaitTooLong(Exception exception)
		=> exception is ConflictException { RetryAfter: { } retryAfter } &&
			retryAfter - DateTimeOffset.Now > MaxRetryAfter;
}
