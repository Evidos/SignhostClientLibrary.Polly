# SignhostClientLibrary.Polly
[![Nuget package](https://img.shields.io/nuget/v/EntrustSignhostClientLibrary.Polly.svg)](https://www.nuget.org/Packages/EntrustSignhostClientLibrary.Polly)

This repository contains the implementation for the Signhost API Retry Client. It provides functionality for interacting with the Signhost API, with automatic retrying on failures using a custom retry policy.

### Install
Get it on NuGet:

`PM> Install-Package EntrustSignhostClientLibrary.Polly`

### Documentation
For full API documentation, please visit [evidos.github.io](https://evidos.github.io).

### Example code

For detailed examples, visit: [https://github.com/Evidos/SignhostClientLibrary/blob/master/README.md](https://github.com/Evidos/SignhostClientLibrary/blob/master/README.md)

```c#
var settings = new SignhostApiClientSettings("YourAppKey", "apikey or usertoken");

var retryClient = new SignhostApiRetryClient(settings);
```

By default a failed call is retried up to three times. When the API answers
`409 Conflict` with a `Retry-After` header, for example when deleting a
transaction that is still being signed, the client waits that long first.

It doesn't retry when the header asks for more than `MaxRetryAfter` (30 seconds
by default), so you can schedule the retry yourself:

```c#
var retryClient = new SignhostApiRetryClient(settings) {
	MaxRetryAfter = TimeSpan.FromSeconds(10),
};
```
