using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace UFileCSharpSDK
{
    public static class HttpClientUtils
    {
        public static void SetHeaders(HttpRequestMessage request, string file, string bucket, string key, string httpVerb)
        {
            // User-Agent
            request.Headers.UserAgent.Clear();
            request.Headers.UserAgent.ParseAdd(Config.GetUserAgent());

            // Content-Type
            if (!string.IsNullOrEmpty(file) && request.Content != null)
            {
                var contentType = Utils.GetMimeType(file);
                request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
            }

            // Authorization
            var authorization = Digest.SignRequestForHttpClient(request, Utils.RequestHeadType.HEAD_FIELD_CHECK, bucket, key);
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("UCloud", authorization.Replace("UCloud ", ""));
        }

        /// <summary>
        /// 复制文件到 HttpContent
        /// </summary>
        public static StreamContent CreateFileContent(string file)
        {
            var fileStream = File.OpenRead(file);
            var content = new StreamContent(fileStream);
            content.Headers.ContentLength = fileStream.Length;
            
            return content;
        }


        /// <summary>
        /// 从 MemoryStream 创建内容
        /// </summary>
        public static ByteArrayContent CreateContentFromMemoryStream(MemoryStream stream, string contentType = null)
        {
            var buffer = stream.ToArray();
            var content = new ByteArrayContent(buffer);
            
            if (!string.IsNullOrEmpty(contentType))
            {
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
            }
            
            content.Headers.ContentLength = buffer.Length;
            return content;
        }
        
        public static async Task<string> GetErrorMessageAsync(HttpResponseMessage response)
        {
            try
            {
                var content = await response.Content.ReadAsStringAsync();
                return UFileErrorSerializer.FormatString(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(content)));
            }
            catch
            {
                return response.ReasonPhrase ?? "Unknown error";
            }
        }

    }
}
