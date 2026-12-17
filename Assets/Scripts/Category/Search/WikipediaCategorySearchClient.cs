// ======================================================
// WikipediaCategorySearchClient.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-12-17
// ======================================================

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Wikipediaのカテゴリ検索APIを管理する
/// API制限を受けたときは処理を止めずに中断し、一定時間ごとに再試行する
/// </summary>
public class WikipediaCategorySearchClient
{
    /// <summary>
    /// API制限で中断したときの通知（引数は再試行の回数）
    /// </summary>
    private readonly Action<int> _onRateLimited;

    /// <summary>
    /// API制限による中断から再開したときの通知
    /// </summary>
    private readonly Action _onRateLimitResolved;

    /// <summary>
    /// Wikipedia APIのURL
    /// </summary>
    private const string API_URL =
        "https://ja.wikipedia.org/w/api.php";

    /// <summary>
    /// カテゴリメンバーの取得上限
    /// </summary>
    private const string CATEGORY_MEMBER_LIMIT = "max";

    /// <summary>
    /// リクエストが多すぎるときのHTTPステータスコード
    /// </summary>
    private const long HTTP_TOO_MANY_REQUESTS = 429;

    /// <summary>
    /// API制限を表すエラーコード
    /// </summary>
    private const string RATE_LIMITED_ERROR_CODE = "ratelimited";

    /// <summary>
    /// サーバー負荷による制限を表すエラーコード
    /// </summary>
    private const string MAX_LAG_ERROR_CODE = "maxlag";

    /// <summary>
    /// API制限で中断したときの再試行間隔（秒）
    /// </summary>
    public const int RATE_LIMIT_RETRY_INTERVAL_SECONDS = 10;

    /// <summary>
    /// コンストラクタ
    /// </summary>
    /// <param name="onRateLimited">API制限で中断したときの通知（引数は再試行の回数）</param>
    /// <param name="onRateLimitResolved">API制限による中断から再開したときの通知</param>
    public WikipediaCategorySearchClient(
        Action<int> onRateLimited = null,
        Action onRateLimitResolved = null)
    {
        _onRateLimited = onRateLimited;
        _onRateLimitResolved = onRateLimitResolved;
    }

    /// <summary>
    /// カテゴリメンバーを取得する
    /// API制限を受けた場合は、取得できるまで一定間隔で再試行する
    /// </summary>
    /// <param name="categoryTitle">カテゴリタイトル</param>
    /// <param name="continuation">次ページ取得用トークン</param>
    /// <param name="cancellationToken">キャンセルトークン</param>
    /// <returns>カテゴリメンバーの取得結果</returns>
    public async UniTask<CategoryMembersApiResponse>
        GetCategoryMembersAsync(
            string categoryTitle,
            string continuation,
            CancellationToken cancellationToken)
    {
        string requestUrl = CreateRequestUrl(
            categoryTitle,
            continuation);

        int retryCount = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            CategoryMembersApiResponse response =
                await SendRequestAsync(
                    requestUrl,
                    cancellationToken);

            // 取得できたら、中断していた場合は再開を通知して返す
            if (response != null)
            {
                if (retryCount > 0)
                {
                    _onRateLimitResolved?.Invoke();
                }

                return response;
            }

            // API制限中は中断し、一定時間待ってから同じリクエストを再試行する
            retryCount++;
            _onRateLimited?.Invoke(retryCount);

            await UniTask.Delay(
                TimeSpan.FromSeconds(RATE_LIMIT_RETRY_INTERVAL_SECONDS),
                DelayType.Realtime,
                PlayerLoopTiming.Update,
                cancellationToken);
        }
    }

    /// <summary>
    /// カテゴリメンバー取得用のリクエストURLを作成する
    /// </summary>
    /// <param name="categoryTitle">カテゴリタイトル</param>
    /// <param name="continuation">次ページ取得用トークン</param>
    /// <returns>リクエストURL</returns>
    private static string CreateRequestUrl(
        string categoryTitle,
        string continuation)
    {
        // APIリクエストURLを作成
        string requestUrl =
            $"{API_URL}?action=query" +
            $"&list=categorymembers" +
            $"&cmtitle={UnityWebRequest.EscapeURL(categoryTitle)}" +
            $"&cmtype=page%7Csubcat" +
            $"&cmnamespace=0%7C14" +
            $"&cmprop=title%7Ctype" +
            $"&cmlimit={CATEGORY_MEMBER_LIMIT}" +
            $"&format=json" +
            $"&formatversion=2";

        // 続きのデータが存在する場合は追加
        if (!string.IsNullOrEmpty(continuation))
        {
            requestUrl +=
                $"&cmcontinue={UnityWebRequest.EscapeURL(continuation)}";
        }

        return requestUrl;
    }

    /// <summary>
    /// APIにリクエストを1回送信する
    /// </summary>
    /// <param name="requestUrl">リクエストURL</param>
    /// <param name="cancellationToken">キャンセルトークン</param>
    /// <returns>取得結果。API制限を受けた場合はnull</returns>
    private static async UniTask<CategoryMembersApiResponse> SendRequestAsync(
        string requestUrl,
        CancellationToken cancellationToken)
    {
        using (UnityWebRequest request =
               UnityWebRequest.Get(requestUrl))
        {
            // API利用者情報を設定
            request.SetRequestHeader(
                "Api-User-Agent",
                "WikipediaGolf/1.0 (Unity)");

            // APIレスポンスを待機
            // UniTaskは通信エラー時にUnityWebRequestExceptionを投げるため、ここでAPI制限を判定する
            try
            {
                await request.SendWebRequest()
                    .ToUniTask(cancellationToken: cancellationToken);
            }
            catch (UnityWebRequestException exception)
            {
                if (exception.ResponseCode == HTTP_TOO_MANY_REQUESTS)
                {
                    return null;
                }

                throw new Exception(
                    $"Wikipedia API通信エラー: {exception.Error}",
                    exception);
            }

            // 通信エラーを確認
            if (request.result != UnityWebRequest.Result.Success)
            {
                if (request.responseCode == HTTP_TOO_MANY_REQUESTS)
                {
                    return null;
                }

                throw new Exception(
                    $"Wikipedia API通信エラー: {request.error}");
            }

            // JSONを解析
            CategoryMembersApiResponse response =
                JsonUtility.FromJson<CategoryMembersApiResponse>(
                    request.downloadHandler.text);

            // 通信は成功でも、本文でAPI制限を返すことがある
            if (IsRateLimitError(response?.error))
            {
                return null;
            }

            if (response?.query?.categorymembers == null)
            {
                throw new Exception(
                    "Wikipedia APIのレスポンスを解析できませんでした。");
            }

            return response;
        }
    }

    /// <summary>
    /// APIのエラーがAPI制限によるものかを判定する
    /// </summary>
    /// <param name="error">APIのエラー情報</param>
    /// <returns>API制限によるエラーならtrue</returns>
    private static bool IsRateLimitError(CategoryMembersError error)
    {
        if (error == null ||
            string.IsNullOrEmpty(error.code))
        {
            return false;
        }

        return error.code == RATE_LIMITED_ERROR_CODE ||
               error.code == MAX_LAG_ERROR_CODE;
    }
}

/// <summary>
/// Wikipedia APIのカテゴリ検索レスポンス
/// </summary>
[Serializable]
public class CategoryMembersApiResponse
{
    public CategoryMembersQuery query;
    public CategoryMembersContinue @continue;
    public CategoryMembersError error;
}

/// <summary>
/// カテゴリ検索結果
/// </summary>
[Serializable]
public class CategoryMembersQuery
{
    public CategoryMember[] categorymembers;
}

/// <summary>
/// カテゴリメンバー情報
/// </summary>
[Serializable]
public class CategoryMember
{
    public int ns;
    public string title;
    public string type;
}

/// <summary>
/// ページング情報
/// </summary>
[Serializable]
public class CategoryMembersContinue
{
    public string cmcontinue;
}

/// <summary>
/// APIのエラー情報
/// </summary>
[Serializable]
public class CategoryMembersError
{
    public string code;
    public string info;
}