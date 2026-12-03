# How a Streamed Call Is Processed

[繁體中文](../../zh-TW/api/api-streamed-calls.md) · [← Docs Index](../README.md)

Polhem.JsonRpc can answer a call with a stream: the method sends items as server-sent events before its response
([How a streamed call is processed](https://github.com/polhem-dev/polhem-jsonrpc/blob/main/docs/streaming.md)).
**Polhem business objects do not stream.** This document explains why, and what a caller that asks for a stream gets
from a Polhem server. Read [How an API call is processed](api-call-flow.md) first: a streamed call to Polhem takes the
same path up to the point where it differs.

## Why business objects do not stream

`PolhemMethodPolicy` publishes only methods that take one parameter. A streaming method takes a second one, its
`IJsonRpcStream<T>`, so it is not published, whatever `ApiAccessControlAttribute` it carries.

The reason is the wire type. `PolhemPayloadFilter` converts a method's return value into its wire response type with
`ApiOutputConverter` before the envelope is sealed. The items of a stream are written while the method runs and never
pass through that step, so they would leave in their business-layer type. The change is recorded in the
[1.17.0 release notes](../changelogs/1.17.0.md#business-objects-do-not-publish-streaming-methods).

## What a caller asking for a stream gets

A caller asks for a stream by naming `text/event-stream` in `Accept`. The HTTP endpoint then takes the streaming path,
but the stream starts only right before a streaming method runs. With Polhem that never happens, so the call is
answered with ordinary JSON.

```mermaid
sequenceDiagram
    participant Cli as Client
    participant H as JsonRpcHttpHandler
    participant D as JsonRpcDispatcher
    participant OF as PolhemObjectFactory
    participant F as Polhem filters

    Cli->>H: POST, Accept: application/json, text/event-stream
    H->>D: DispatchStreamingAsync
    D->>OF: CreateObject: API key and authorization checks
    D->>D: Find the action (PolhemMethodPolicy)
    alt A method that is published
        D->>F: Access check, envelope, call
        F-->>D: Result
        D-->>H: Final response
        H-->>Cli: 200, application/json
    else A streaming method, or no such method
        D-->>H: -32601 Method not found
        H-->>Cli: application/json
    end
```

- **The checks are the same.** The API key, the access token and the access filter run before anything streams, as
  for every call.
- **A streaming method is answered as one that does not exist**, the same as any method the policy does not publish.
- **A published method answers once**, and a client reading the stream sees a call with no items.
- **An `Encrypted` result is bound to the streaming path.** The payload filter of Polhem.JsonRpc seals the result of a
  call that arrived through the streaming path as the end of a stream with no items, so it opens only with the
  streaming opener of `PayloadConnector.InvokeStreamingAsync`, not as an ordinary result. See
  [Encrypted streams](https://github.com/polhem-dev/polhem-jsonrpc/blob/main/docs/streaming.md#encrypted-streams).

## The framework's clients

`PolhemApiClient` and its connectors make only ordinary calls. The remote provider's `HttpTransport` does not name
`text/event-stream` on an ordinary call, and the local provider calls the dispatcher in process, so none of the above
applies to them. A client in another language that calls Polhem sends ordinary requests as well
([JSON-RPC Frontend Integration](jsonrpc-frontend-integration.md)).

## See also

- [How an API call is processed](api-call-flow.md)
- Polhem.JsonRpc: [How a streamed call is processed](https://github.com/polhem-dev/polhem-jsonrpc/blob/main/docs/streaming.md)
