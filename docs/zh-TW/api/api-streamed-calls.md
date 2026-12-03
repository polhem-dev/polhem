<!-- source: en/api/api-streamed-calls.md blob: 26ed01470ada2f7c1e7ac902e50bdb279f9cba5f -->
# 一次串流呼叫的處理流程

[English](../../en/api/api-streamed-calls.md) · [← 文件索引](../README.md)

Polhem.JsonRpc 可以用串流回答一次呼叫：方法在回應之前，以 server-sent events 送出多個項目
（[一次串流呼叫的處理流程](https://github.com/polhem-dev/polhem-jsonrpc/blob/main/docs/streaming.zh-TW.md)）。
**Polhem 的 business object 不做串流。** 本文說明原因，以及要求串流的呼叫者從 Polhem 伺服器會拿到什麼。請先讀
[一次 API 呼叫的處理流程](api-call-flow.md)：串流呼叫在分歧點之前走的是同一條路徑。

## business object 為什麼不做串流

`PolhemMethodPolicy` 只公開接受一個參數的方法。串流方法還有第二個參數，也就是它的 `IJsonRpcStream<T>`，所以不論標了什麼
`ApiAccessControlAttribute`，都不會公開。

原因在 wire 型別。`PolhemPayloadFilter` 在封裝外殼之前，以 `ApiOutputConverter` 把方法的回傳值轉成 wire 回應型別。串流的
項目是在方法執行中寫出的，不會經過這一步，會以 business 層的型別送出去。這項變更記在
[1.17.0 版本說明](../changelogs/1.17.0.md#business-object-不公開串流方法)。

## 要求串流的呼叫者會拿到什麼

呼叫者在 `Accept` 寫明 `text/event-stream`，就是要求串流。HTTP 端點這時會走串流路徑，但串流要到串流方法即將執行時才開始。
在 Polhem 上這永遠不會發生，所以呼叫以一般 JSON 回答。

```mermaid
sequenceDiagram
    participant Cli as 用戶端
    participant H as JsonRpcHttpHandler
    participant D as JsonRpcDispatcher
    participant OF as PolhemObjectFactory
    participant F as Polhem 的 filter

    Cli->>H: POST，Accept: application/json, text/event-stream
    H->>D: DispatchStreamingAsync
    D->>OF: CreateObject：API 金鑰與授權檢查
    D->>D: 找 action（PolhemMethodPolicy）
    alt 有公開的方法
        D->>F: 存取檢查、外殼、呼叫
        F-->>D: 結果
        D-->>H: 最終回應
        H-->>Cli: 200，application/json
    else 串流方法，或沒有這個方法
        D-->>H: -32601 Method not found
        H-->>Cli: application/json
    end
```

- **檢查都一樣。** API 金鑰、access token 與存取 filter 都在任何串流開始之前執行，與每次呼叫相同。
- **串流方法被當作不存在回答**，與任何 policy 不公開的方法相同。
- **有公開的方法只回答一次**，讀串流的用戶端看到的是一次沒有項目的呼叫。
- **`Encrypted` 的結果綁定串流路徑。** 經串流路徑進來的呼叫，Polhem.JsonRpc 的 payload filter 會把結果封裝成「沒有項目的串流
  結尾」，所以只能以 `PayloadConnector.InvokeStreamingAsync` 的串流開啟方式打開，不能當作一般結果打開。見
  [加密的串流](https://github.com/polhem-dev/polhem-jsonrpc/blob/main/docs/streaming.zh-TW.md#加密的串流)。

## 框架的用戶端

`PolhemApiClient` 與它的 connector 只發一般呼叫。remote provider 的 `HttpTransport` 在一般呼叫上不寫
`text/event-stream`，local provider 則在同一程序內呼叫 dispatcher，所以上述情形都不適用於它們。以其他語言呼叫 Polhem 的
用戶端也一樣送一般請求（[JSON-RPC 前端整合](jsonrpc-frontend-integration.md)）。

## 延伸閱讀

- [一次 API 呼叫的處理流程](api-call-flow.md)
- Polhem.JsonRpc：[一次串流呼叫的處理流程](https://github.com/polhem-dev/polhem-jsonrpc/blob/main/docs/streaming.zh-TW.md)
