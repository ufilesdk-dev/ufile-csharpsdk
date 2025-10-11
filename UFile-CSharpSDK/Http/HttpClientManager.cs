using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Text;

namespace UFileCSharpSDK
{
    /// <summary>
    /// HttpClient管理器
    /// 替代HttpWebRequest实现
    /// </summary>
    public sealed class HttpClientManager : IDisposable
    {
        private static readonly Lazy<HttpClientManager> _instance = 
            new Lazy<HttpClientManager>(() => new HttpClientManager());
        
        private readonly HttpClient _httpClient;
        private bool _disposed = false;
        
        public static HttpClientManager Instance => _instance.Value;
        
        private HttpClientManager()
        {
            var handler = new HttpClientHandler()
            {
                UseCookies = false 
            };

            _httpClient = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromMinutes(30) // 设置30分钟超时
            };
            
        }


        /// <summary>
        /// 异步发送HTTP请求
        /// </summary>
        public async Task<HttpResponseMessage> SendRequestAsync(HttpRequestMessage request, 
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(HttpClientManager));

            try
            {
                var response = await _httpClient.SendAsync(request, cancellationToken);
                return response;
            }
            catch (HttpRequestException ex)
            {
                throw new Exception($"HTTP请求失败: {ex.Message}", ex);
            }
            catch (TaskCanceledException ex)
            {
                if (ex.CancellationToken.IsCancellationRequested)
                    throw new Exception("请求被取消", ex);
                else
                    throw new Exception("请求超时", ex);
            }
        }

 
        public HttpRequestMessage CreateRequest(HttpMethod method, string uri, HttpContent content = null)
        {
            var request = new HttpRequestMessage(method, uri);
            if (content != null)
            {
                request.Content = content;
            }
            return request;
        }


        /// <summary>
        /// 异步处理响应流，复制到目标流
        /// </summary>
        public async Task CopyResponseStreamAsync(Stream responseStream, Stream targetStream, 
            CancellationToken cancellationToken = default(CancellationToken))
        {
            const int bufferSize = 1024;
            var buffer = new byte[bufferSize];
            int bytesRead;

            while ((bytesRead = await responseStream.ReadAsync(buffer, 0, bufferSize, cancellationToken)) > 0)
            {
                await targetStream.WriteAsync(buffer, 0, bytesRead, cancellationToken);
            }
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            if (!_disposed)
            {
                _httpClient?.Dispose();
                _disposed = true;
            }
        }


        ~HttpClientManager()
        {
            Dispose();
        }
    }
    
}
