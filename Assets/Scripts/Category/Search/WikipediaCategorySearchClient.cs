// ======================================================
// WikipediaCategorySearchClient.cs
// 作成者   : 高橋一翔
// 作成日時 : 2026-11-30
// 更新日時 : 2026-11-30
// ======================================================

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Wikipediaのカテゴリ検索APIを管理する
/// </summary>
public class WikipediaCategorySearchClient
{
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
    /// カテゴリメンバーを取得する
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

        using (UnityWebRequest request =
               UnityWebRequest.Get(requestUrl))
        {
            // API利用者情報を設定
            request.SetRequestHeader(
                "Api-User-Agent",
                "WikipediaGolf/1.0 (Unity)");

            // APIレスポンスを待機
            await request.SendWebRequest()
                .ToUniTask(cancellationToken: cancellationToken);

            // 通信エラーを確認
            if (request.result != UnityWebRequest.Result.Success)
            {
                throw new Exception(
                    $"Wikipedia API通信エラー: {request.error}");
            }

            // JSONを解析
            CategoryMembersApiResponse response =
                JsonUtility.FromJson<CategoryMembersApiResponse>(
                    request.downloadHandler.text);

            if (response?.query?.categorymembers == null)
            {
                throw new Exception(
                    "Wikipedia APIのレスポンスを解析できませんでした。");
            }

            return response;
        }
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