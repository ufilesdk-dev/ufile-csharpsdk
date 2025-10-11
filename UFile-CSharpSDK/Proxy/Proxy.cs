using System;
using System.Net;
using System.Net.Http;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;

namespace UFileCSharpSDK
{

	public class Proxy
	{
		public static void GetFile(string bucket, string key, Stream stream)
		{
            HttpWebRequest request = null;
            HttpWebResponse response = null;
            try
            {
                request = (HttpWebRequest)WebRequest.Create(Utils.GetURL(bucket, key));
                request.KeepAlive = false;
                Utils.SetHeaders(request, string.Empty, bucket, key, "GET");

                response = HttpWebResponseExt.GetResponseNoException(request);
                Stream body = response.GetResponseStream();
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    string e = UFileErrorSerializer.FormatString(body);
                    throw new Exception(string.Format("{0} {1}", response.StatusDescription, e));
                }

                int bytesRead;
                byte[] buffer = new byte[1024];
                while ((bytesRead = body.Read(buffer, 0, buffer.Length)) != 0)
                    stream.Write(buffer, 0, bytesRead);
            }
            catch (Exception e)
            {
                Console.WriteLine(e.ToString());
                throw;
            }
            finally {
                if (request != null) request.Abort();
                if (response != null) response.Close();
            }
			return;
		}

        [Obsolete("use method DeleteFileV2")]
		public static string DeleteFile(string bucket, string key)
		{
			string strResult = string.Empty;
            HttpWebRequest request = null;
            HttpWebResponse response = null;
            try
            {
                request = (HttpWebRequest)WebRequest.Create(Utils.GetURL(bucket, key));
                request.KeepAlive = false;
                Utils.SetHeaders(request, string.Empty, bucket, key, "DELETE");

                response = HttpWebResponseExt.GetResponseNoException(request);
                Stream body = response.GetResponseStream();
                if (response.StatusCode != HttpStatusCode.NoContent)
                {
                    string e = UFileErrorSerializer.FormatString(body);
                    throw new Exception(string.Format("{0} {1}", response.StatusDescription, e));
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e.ToString());
                throw;
            }
            finally
            {
                if (request != null) request.Abort();
                if (response != null) response.Close();
            }
			return strResult;
		}

        public static void DeleteFileV2(string bucket, string key) {
            try
            {
                DeleteFileV2Async(bucket, key).GetAwaiter().GetResult();
            }
            catch (AggregateException ex)
            {
                throw ex.InnerException ?? ex;
            }
        }
        
        public static void DeleteFileAsync(string bucket, string key, Action<bool, Exception> callback = null)
        {
            ThreadPool.QueueUserWorkItem(_ => {
                try {
                    DeleteFileV2(bucket, key);  // 使用V2版本（HttpClient实现）
                    callback?.Invoke(true, null);  
                } catch (Exception ex) {
                    callback?.Invoke(false, ex);    
                }
            });
        }

        [Obsolete("use method PutFileV2")]
		public static string PutFile(string bucket, string key, string file) 
		{
			if (!System.IO.File.Exists(file)) {
				throw new Exception(string.Format("{0} does not exist", file));
			}
			string strResult = string.Empty;
            HttpWebRequest request = null;
            HttpWebResponse response = null;
            try
            {
                string url = Utils.GetURL(bucket, key);
                request = (HttpWebRequest)WebRequest.Create(url);
                request.KeepAlive = false;
                Utils.SetHeaders(request, file, bucket, key, "PUT");
                Utils.CopyFile(request, file);

                response = HttpWebResponseExt.GetResponseNoException(request);
                Stream body = response.GetResponseStream();
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    string e = UFileErrorSerializer.FormatString(body);
                    throw new Exception(string.Format("{0} {1}", response.StatusDescription, e));
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e.ToString());
                throw;
            }
            finally
            {
                if (request != null) request.Abort();
                if (response != null) response.Close();
            }
			return strResult;
		}

        public static void PutFileV2(string bucket, string key, string file) {
            try
            {
                PutFileV2Async(bucket, key, file).GetAwaiter().GetResult();
            }
            catch (AggregateException ex)
            {
                throw ex.InnerException ?? ex;
            }
        }

        public class MInitResponse {

            public void Parse(Stream stream) {

                if (null == stream) {
                    throw new Exception("null stream to call MInitResponse.Parse");
                }

                try
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(MInitResponse));
                    MInitResponse obj = (MInitResponse)ser.ReadObject(stream);
                    
                    this.UploadId = obj.GetUploadId();
                    this.BlkSize = obj.GetBlkSize();
                }catch(Exception e){
                    Console.WriteLine(e.ToString());
                    throw;
                }
            }

            public string GetUploadId() { return UploadId; }
            public long GetBlkSize() { return BlkSize; }
            //must be public because json deserialization
            public string UploadId;
            public long BlkSize;
        };

        public class MUploadResponse {
            public void Parse(Stream stream)
            {

                if (null == stream)
                {
                    throw new Exception("null stream to call MInitResponse.Parse");
                }

                try
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(MInitResponse));
                    MUploadResponse obj = (MUploadResponse)ser.ReadObject(stream);
                    this.PartNumber = obj.GetPartNumber();
                }
                catch (Exception e)
                {
                    Console.WriteLine(e.ToString());
                    throw;
                }
            }

            public long GetPartNumber() { return PartNumber; }

            public long PartNumber;
        };

        //NOTE: concurrently upload is NOT supported
        public class MultiUploader {

            public enum PROCESS_TYPE{
                MINIT = 0,
                MUPLOAD,
                MFINISH,
                MCANCEL
            };

            public MultiUploader(string bucket, string key, string file) {
                m_bucket = bucket;
                m_key = key;
                m_filename = file;
                m_part_number = 0;
                m_etags = new List<string>();
                try
                {
                    m_file = File.OpenRead(file);
                }catch(Exception e){
                    Console.WriteLine(string.Format("open file {0} fail:{1}", file, e.ToString()));
                    throw;
                }
            }

            ~MultiUploader() {
                m_file.Close();
            }
            public void MInit() {

                HttpWebRequest request = null;
                HttpWebResponse response = null;
                try
                {
                    string url = URL(PROCESS_TYPE.MINIT);
                    request = (HttpWebRequest)WebRequest.Create(url);
                    request.Method = "POST";
                    request.KeepAlive = false;
                    Utils.SetHeaders(request, "", m_bucket, m_key, "POST");
                    response = HttpWebResponseExt.GetResponseNoException(request);
                    Stream body = response.GetResponseStream();

                    if (response.StatusCode != HttpStatusCode.OK)
                    {
                        string e = UFileErrorSerializer.FormatString(body);
                        throw new Exception(string.Format("{0} {1}", response.StatusDescription, e));
                    }

                    //parsing to get the uploadid & blksize
                    MInitResponse minitRes = new MInitResponse();
                    minitRes.Parse(body);

                    m_uploadid = minitRes.GetUploadId();
                    m_blk_size = minitRes.GetBlkSize();
                }
                catch (Exception e)
                {
                    Console.WriteLine(e.ToString());
                    throw;
                }
                finally
                {
                    if (request != null) request.Abort();
                    if (response != null) response.Close();
                }
            }

            //part == -1 means the caller wants to upload all the parts one after after another
            //otherwise,MUpload will only upload one indicated part(for example,you need to upload
            //the same part when this part upload failed before)
            public void MUpload(long part = -1) {

                long total_parts_upload = -1;
                if (part == -1)
                {
                    m_part_number = 0;
                }
                else {
                    m_part_number = part;
                    total_parts_upload = 1;
                }

                HttpWebRequest request = null;
                HttpWebResponse response = null;
                try
                {

                    long parts_uploaded = 0;
                    bool finished = false;
                    int retry_count = 3, i = 0;
                    while (true)
                    {
                        if (finished || (total_parts_upload != -1 && parts_uploaded >= total_parts_upload)) break;

                        string url = URL(PROCESS_TYPE.MUPLOAD);
                        request = (HttpWebRequest)WebRequest.Create(url);
                        request.Method = "PUT";
                        request.KeepAlive = false;

                        Utils.SetHeaders(request, m_filename, m_bucket, m_key, "PUT");
                        m_file.Seek(m_part_number * m_blk_size, 0);

                        MemoryStream ms = new MemoryStream();
                        long n = Utils.CopyNBit(ms, m_file, m_blk_size);
                        if (n < m_blk_size)
                        {
                            finished = true;
                            if (n == 0) break;
                        }
                        ms.Position = 0;
                        //set content-length
                        request.ContentLength = n;
                        Utils.CopyNBit(request.GetRequestStream(), ms, n);

                        response = HttpWebResponseExt.GetResponseNoException(request);
                        Stream body = response.GetResponseStream();

                        if (response.StatusCode != HttpStatusCode.OK)
                        {
                            if (i < retry_count - 1)
                            {
                                finished = false;
                                response.Close();
                                i += 1;
                                Thread.Sleep(1000);
                                continue;
                            }
                            else
                            {
                                finished = true;
                                string e = UFileErrorSerializer.FormatString(body);
                                throw new Exception(string.Format("{0} {1}", response.StatusDescription, e));
                            }
                        }
                        else
                        {
                            string etag = response.GetResponseHeader("ETag");
                            m_etags.Add(etag);
                        }
                        response.Close();

                        m_part_number += 1;
                        parts_uploaded += 1;
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine(e.ToString());
                    throw;
                }
                finally
                {
                    if (request != null) request.Abort();
                    if (response != null) response.Close();
                }
            }

            public void CheckEtag(string local_etag_1st, string file)
            {
                string local_etag_2nd = Utils.CalcEtag(file);

                string remote_etag = Utils.EtagByEtags(m_etags);

                try
                {
                    if (local_etag_1st != local_etag_2nd)
                    {
                        throw new Exception(string.Format("local_etag_1st {0} != local_etag_2nd {1}", local_etag_1st, local_etag_2nd));
                    }

                    if (local_etag_1st != remote_etag)
                    {
                        throw new Exception(string.Format("local_etag {0} != remote_etag {1}", local_etag_1st, remote_etag));
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine(e.ToString());
                    throw;
                }
            }

            public void MFinish() {

                HttpWebRequest request = null;
                HttpWebResponse response = null;
                try
                {
                    string url = URL(PROCESS_TYPE.MFINISH);
                    request = (HttpWebRequest)WebRequest.Create(url);
                    request.Method = "POST";
                    request.KeepAlive = false;
                    Utils.SetHeaders(request, "", m_bucket, m_key, "POST");

                    MemoryStream ms = new MemoryStream();
                    StreamWriter sw = new StreamWriter(ms);
                    for (int idx = 0; idx < m_etags.Count; ++idx)
                    {
                        if (idx != m_etags.Count - 1) {
                            sw.Write(m_etags[idx] + ",");
                        }
                        else{
                            sw.Write(m_etags[idx]);
                        }
                    }

                    sw.Flush();
                    ms.Position = 0;
                    Utils.Copy(request.GetRequestStream(), ms);

                    response = HttpWebResponseExt.GetResponseNoException(request);
                    Stream body = response.GetResponseStream();
                    if (response.StatusCode != HttpStatusCode.OK)
                    {
                        string e = UFileErrorSerializer.FormatString(body);
                        throw new Exception(string.Format("{0} {1}", response.StatusDescription, e));
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine(e.ToString());
                    throw;
                }
                finally {
                    if (request != null) request.Abort();
                    if (response != null) response.Close();
                }
            }

            public bool IfLastPart() {
                FileInfo fi = new FileInfo(m_filename);
                long filesize = fi.Length;
                long last_part = filesize / m_blk_size;
                if (filesize % m_blk_size == 0) --last_part;
                return last_part == m_part_number;
            }

            private string URL(PROCESS_TYPE type) {
                string encodedKey = System.Web.HttpUtility.UrlEncode(m_key);
                encodedKey = encodedKey.Replace("+", "%20");
                switch (type) {
                    case PROCESS_TYPE.MINIT:
                        return string.Format("http://{0}{1}/{2}?uploads", m_bucket, Config.UCLOUD_PROXY_SUFFIX, encodedKey);
                    case PROCESS_TYPE.MUPLOAD:
                        return string.Format("http://{0}{1}/{2}?uploadId={3}&partNumber={4}", m_bucket, Config.UCLOUD_PROXY_SUFFIX, encodedKey, m_uploadid, m_part_number);
                    case PROCESS_TYPE.MFINISH:
                        return string.Format("http://{0}{1}/{2}?uploadId={3}", m_bucket, Config.UCLOUD_PROXY_SUFFIX, encodedKey, m_uploadid);
                    case PROCESS_TYPE.MCANCEL:
                        return string.Format("http://{0}{1}/{2}?uploadId={3}", m_bucket, Config.UCLOUD_PROXY_SUFFIX, encodedKey, m_uploadid);
                    default:
                        throw new Exception("invalid url type for multiuploader");
                }
            }

            private string m_bucket;
            private string m_key;
            private string m_filename;
            private string m_uploadid;
            private long m_blk_size;
            private long m_part_number;
            private FileStream m_file;
            private List<string> m_etags;
        };
        #region HttpClient版本的方法

        /// <summary>
        /// 基于HttpClient的分片上传（V2版本）
        /// </summary>
        public class MultiUploaderV2 {

            public enum PROCESS_TYPE{
                MINIT = 0,
                MUPLOAD,
                MFINISH,
                MCANCEL
            };

            public MultiUploaderV2(string bucket, string key, string file) {
                m_bucket = bucket;
                m_key = key;
                m_filename = file;
                m_part_number = 0;
                m_etags = new List<string>();
                try
                {
                    m_file = File.OpenRead(file);
                }catch(Exception e){
                    Console.WriteLine(string.Format("open file {0} fail:{1}", file, e.ToString()));
                    throw;
                }
            }

            ~MultiUploaderV2() {
                m_file?.Close();
            }

        
            public void MInit() {
                try
                {
                    MInitAsync().GetAwaiter().GetResult();
                }
                catch (AggregateException ex)
                {
                    throw ex.InnerException ?? ex;
                }
            }

           
            public async Task MInitAsync(CancellationToken cancellationToken = default(CancellationToken))
            {
                HttpRequestMessage request = null;
                HttpResponseMessage response = null;
                
                try
                {
                    string url = URL(PROCESS_TYPE.MINIT);
                    request = HttpClientManager.Instance.CreateRequest(HttpMethod.Post, url);
                    
                    // 设置请求头
                    HttpClientUtils.SetHeaders(request, "", m_bucket, m_key, "POST");

                    response = await HttpClientManager.Instance.SendRequestAsync(request, cancellationToken);
                    
                    if (response.StatusCode != HttpStatusCode.OK)
                    {
                        string errorMessage = await HttpClientUtils.GetErrorMessageAsync(response);
                        throw new Exception(string.Format("{0} {1}", response.ReasonPhrase, errorMessage));
                    }

                    // 解析响应获取uploadId和blkSize
                    using (var responseStream = await response.Content.ReadAsStreamAsync())
                    {
                        MInitResponse minitRes = new MInitResponse();
                        minitRes.Parse(responseStream);

                        m_uploadid = minitRes.GetUploadId();
                        m_blk_size = minitRes.GetBlkSize();
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine(e.ToString());
                    throw;
                }
                finally
                {
                    request?.Dispose();
                    response?.Dispose();
                }
            }
            
            public void MUpload(long part = -1) {
                try
                {
                    MUploadAsync(part).GetAwaiter().GetResult();
                }
                catch (AggregateException ex)
                {
                    throw ex.InnerException ?? ex;
                }
            }

            /// <summary>
            /// 异步上传分片
            /// </summary>
            /// <param name="part">分片编号，-1表示上传所有分片</param>
            /// <param name="cancellationToken">取消令牌</param>
            public async Task MUploadAsync(long part = -1, CancellationToken cancellationToken = default(CancellationToken))
            {
                long total_parts_upload = -1;
                if (part == -1)
                {
                    m_part_number = 0;
                }
                else {
                    m_part_number = part;
                    total_parts_upload = 1;
                }

                HttpRequestMessage request = null;
                HttpResponseMessage response = null;
                
                try
                {
                    long parts_uploaded = 0;
                    bool finished = false;
                    int retry_count = 3, i = 0;
                    
                    while (true)
                    {
                        if (finished || (total_parts_upload != -1 && parts_uploaded >= total_parts_upload)) break;
                        var url = URL(PROCESS_TYPE.MUPLOAD);
                        
                        // 读取分片数据
                        long seekPosition = m_part_number * m_blk_size;
                        m_file.Seek(seekPosition, 0);
                        MemoryStream ms = new MemoryStream();
                        long n = Utils.CopyNBit(ms, m_file, m_blk_size);
                        
                        if (n < m_blk_size)
                        {
                            finished = true;
                            if (n == 0) break;
                        }
                        
                        ms.Position = 0;

                        // 创建HTTP请求
                        var content = HttpClientUtils.CreateContentFromMemoryStream(ms);
                        request = HttpClientManager.Instance.CreateRequest(HttpMethod.Put, url, content);
                        
                        // 设置请求头
                        HttpClientUtils.SetHeaders(request, m_filename, m_bucket, m_key, "PUT");
                        var startTime = DateTime.Now;
                        response = await HttpClientManager.Instance.SendRequestAsync(request, cancellationToken);
                        var elapsed = DateTime.Now - startTime;
                        

                        if (response.StatusCode != HttpStatusCode.OK)
                        {
                            if (i < retry_count - 1)
                            {
                                Console.WriteLine($"MultiUploaderV2: Part {m_part_number + 1} upload failed ({response.StatusCode}), retry {i + 1}...");
                                finished = false;
                                response?.Dispose();
                                request?.Dispose();
                                i += 1;
                                await Task.Delay(1000, cancellationToken); // 等待1秒后重试
                                continue;
                            }
                            else
                            {
                                finished = true;
                                string errorMessage = await HttpClientUtils.GetErrorMessageAsync(response);
                                throw new Exception(string.Format("{0} {1}", response.ReasonPhrase, errorMessage));
                            }
                        }
                        else
                        {
                            // 获取ETag
                            string etag = response.Headers.ETag?.Tag ?? "";
                            if (!string.IsNullOrEmpty(etag))
                            {
                                m_etags.Add(etag);
                            }
                            Console.WriteLine($"MultiUploaderV2: Part {m_part_number + 1} uploaded successfully ({n} bytes)");
                        }
                        
                        response?.Dispose();
                        request?.Dispose();
                        ms?.Dispose();

                        m_part_number += 1;
                        parts_uploaded += 1;
                        i = 0; // 重置重试计数器
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine(e.ToString());
                    throw;
                }
                finally
                {
                    request?.Dispose();
                    response?.Dispose();
                }
            }

      
            public void CheckEtag(string local_etag_1st, string file)
            {
                string local_etag_2nd = Utils.CalcEtag(file);
                string remote_etag = Utils.EtagByEtags(m_etags);

                try
                {
                    if (local_etag_1st != local_etag_2nd)
                    {
                        throw new Exception(string.Format("local_etag_1st {0} != local_etag_2nd {1}", local_etag_1st, local_etag_2nd));
                    }

                    if (local_etag_1st != remote_etag)
                    {
                        throw new Exception(string.Format("local_etag {0} != remote_etag {1}", local_etag_1st, remote_etag));
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine(e.ToString());
                    throw;
                }
            }

           
            public void MFinish() {
                try
                {
                    MFinishAsync().GetAwaiter().GetResult();
                }
                catch (AggregateException ex)
                {
                    throw ex.InnerException ?? ex;
                }
            }

            /// <summary>
            /// 异步完成分片上传
            /// </summary>
            public async Task MFinishAsync(CancellationToken cancellationToken = default(CancellationToken))
            {
                HttpRequestMessage request = null;
                HttpResponseMessage response = null;
                
                try
                {
                    string url = URL(PROCESS_TYPE.MFINISH);
                    
                    // 构建ETag列表字符串
                    StringBuilder etagBuilder = new StringBuilder();
                    for (int idx = 0; idx < m_etags.Count; ++idx)
                    {
                        if (idx != m_etags.Count - 1) {
                            etagBuilder.Append(m_etags[idx] + ",");
                        }
                        else{
                            etagBuilder.Append(m_etags[idx]);
                        }
                    }

                    // 创建请求内容
                    var content = new StringContent(etagBuilder.ToString(), Encoding.UTF8, "text/plain");
                    request = HttpClientManager.Instance.CreateRequest(HttpMethod.Post, url, content);
                    
                    // 设置请求头
                    HttpClientUtils.SetHeaders(request, "", m_bucket, m_key, "POST");

                    response = await HttpClientManager.Instance.SendRequestAsync(request, cancellationToken);
                    
                    if (response.StatusCode != HttpStatusCode.OK)
                    {
                        string errorMessage = await HttpClientUtils.GetErrorMessageAsync(response);
                        throw new Exception(string.Format("{0} {1}", response.ReasonPhrase, errorMessage));
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine(e.ToString());
                    throw;
                }
                finally {
                    request?.Dispose();
                    response?.Dispose();
                }
            }

      
            public bool IfLastPart() {
                FileInfo fi = new FileInfo(m_filename);
                long filesize = fi.Length;
                long last_part = filesize / m_blk_size;
                if (filesize % m_blk_size == 0) --last_part;
                return last_part == m_part_number;
            }

   
            private string URL(PROCESS_TYPE type) {
                string encodedKey = System.Web.HttpUtility.UrlEncode(m_key);
                encodedKey = encodedKey.Replace("+", "%20");
                switch (type) {
                    case PROCESS_TYPE.MINIT:
                        return string.Format("http://{0}{1}/{2}?uploads", m_bucket, Config.UCLOUD_PROXY_SUFFIX, encodedKey);
                    case PROCESS_TYPE.MUPLOAD:
                        return string.Format("http://{0}{1}/{2}?uploadId={3}&partNumber={4}", m_bucket, Config.UCLOUD_PROXY_SUFFIX, encodedKey, m_uploadid, m_part_number);
                    case PROCESS_TYPE.MFINISH:
                        return string.Format("http://{0}{1}/{2}?uploadId={3}", m_bucket, Config.UCLOUD_PROXY_SUFFIX, encodedKey, m_uploadid);
                    case PROCESS_TYPE.MCANCEL:
                        return string.Format("http://{0}{1}/{2}?uploadId={3}", m_bucket, Config.UCLOUD_PROXY_SUFFIX, encodedKey, m_uploadid);
                    default:
                        throw new Exception("invalid url type for multiuploader");
                }
            }

            private string m_bucket;
            private string m_key;
            private string m_filename;
            private string m_uploadid;
            private long m_blk_size;
            private long m_part_number;
            private FileStream m_file;
            private List<string> m_etags;
        };

       
        
        
        
        public static void GetFileV2(string bucket, string key, Stream stream)
        {
            try
            {
                GetFileV2Async(bucket, key, stream).GetAwaiter().GetResult();
            }
            catch (AggregateException ex)
            {
                throw ex.InnerException ?? ex;
            }
        }

        /// <summary>
        /// 使用HttpClient异步下载文件（V2版本）
        /// </summary>
        public static async Task GetFileV2Async(string bucket, string key, Stream stream, 
            CancellationToken cancellationToken = default(CancellationToken))
        {
            HttpRequestMessage request = null;
            HttpResponseMessage response = null;
            
            try
            {
                var url = Utils.GetURL(bucket, key);
                request = HttpClientManager.Instance.CreateRequest(HttpMethod.Get, url);
                
                // 设置请求头
                HttpClientUtils.SetHeaders(request, string.Empty, bucket, key, "GET");

                response = await HttpClientManager.Instance.SendRequestAsync(request, cancellationToken);
                
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    string errorMessage = await HttpClientUtils.GetErrorMessageAsync(response);
                    throw new Exception($"{response.ReasonPhrase} {errorMessage}");
                }

                using (var responseStream = await response.Content.ReadAsStreamAsync())
                {
                    await HttpClientManager.Instance.CopyResponseStreamAsync(responseStream, stream, cancellationToken);
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e.ToString());
                throw;
            }
            finally
            {
                request?.Dispose();
                response?.Dispose();
            }
        }


        /// <summary>
        /// 使用HttpClient异步删除文件（V2版本）
        /// </summary>
        public static async Task DeleteFileV2Async(string bucket, string key, 
            CancellationToken cancellationToken = default(CancellationToken))
        {
            HttpRequestMessage request = null;
            HttpResponseMessage response = null;
            
            try
            {
                var url = Utils.GetURL(bucket, key);
                request = HttpClientManager.Instance.CreateRequest(HttpMethod.Delete, url);
                
                // 设置请求头
                HttpClientUtils.SetHeaders(request, string.Empty, bucket, key, "DELETE");

                response = await HttpClientManager.Instance.SendRequestAsync(request, cancellationToken);
                
                if (response.StatusCode != HttpStatusCode.NoContent)
                {
                    string errorMessage = await HttpClientUtils.GetErrorMessageAsync(response);
                    throw new Exception($"{response.ReasonPhrase} {errorMessage}");
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e.ToString());
                throw;
            }
            finally
            {
                request?.Dispose();
                response?.Dispose();
            }
        }

        /// <summary>
        /// 使用HttpClient异步删除文件（带回调，V2版本）
        /// </summary>
        public static void DeleteFileV2Callback(string bucket, string key, Action<bool, Exception> callback = null)
        {
            Task.Run(async () => {
                try 
                {
                    await DeleteFileV2Async(bucket, key);
                    callback?.Invoke(true, null);
                } 
                catch (Exception ex) 
                {
                    callback?.Invoke(false, ex);
                }
            });
        }

        /// <summary>
        /// 使用HttpClient上传文件（V2版本）
        /// </summary>
        public static async Task PutFileV2Async(string bucket, string key, string file, 
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (!System.IO.File.Exists(file))
            {
                throw new Exception(string.Format("{0} does not exist", file));
            }

            HttpRequestMessage request = null;
            HttpResponseMessage response = null;
            
            try
            {
                var url = Utils.GetURL(bucket, key);
                
                // 创建文件内容
                var fileContent = HttpClientUtils.CreateFileContent(file);
                request = HttpClientManager.Instance.CreateRequest(HttpMethod.Put, url, fileContent);
                
                // 设置请求头
                HttpClientUtils.SetHeaders(request, file, bucket, key, "PUT");

                response = await HttpClientManager.Instance.SendRequestAsync(request, cancellationToken);
                
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    string errorMessage = await HttpClientUtils.GetErrorMessageAsync(response);
                    throw new Exception($"{response.ReasonPhrase} {errorMessage}");
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e.ToString());
                throw;
            }
            finally
            {
                request?.Dispose();
                response?.Dispose();
            }
        }

        #endregion

	}
}