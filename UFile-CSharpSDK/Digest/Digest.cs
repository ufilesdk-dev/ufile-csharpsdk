using System;
using System.Net;
using System.Net.Http;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;
using System.Linq;

namespace UFileCSharpSDK
{
	public class Digest
	{
		private static string CanonicalizedUCloudHeaders(WebHeaderCollection header) 
		{
			string canoncializedUCloudHeaders = string.Empty;
			SortedDictionary<string, string> headerMap = new SortedDictionary<string, string> ();
			for (int i = 0; i < header.Count; ++i) {
				string headerKey = header.GetKey (i);
				if (headerKey.ToLower().StartsWith ("x-ucloud-")) {
					foreach (string value in header.GetValues(i)) {
						if (headerMap.ContainsKey (headerKey)) {
							headerMap [headerKey] += value;
							headerMap [headerKey] += @",";
						} else {
							headerMap.Add (headerKey, value);
						}
					}
				}
			}
			foreach (KeyValuePair<string, string> item in headerMap) {
				canoncializedUCloudHeaders += (item.Key + @":" + item.Value + @"\n");
			}
			return canoncializedUCloudHeaders;
		}
		private static string CanonicalizedResource(string bucket, string key)
		{
			return "/" + bucket + "/" + key;
		}
		public static string SignRequst (HttpWebRequest request, Utils.RequestHeadType type, string bucket, string key) 
		{
			string Authorization = string.Empty;
			string StringToSign = string.Empty;
			switch (type) {
			case Utils.RequestHeadType.HEAD_FIELD_CHECK:
				Authorization += "UCloud ";
				Authorization += Config.UCLOUD_PUBLIC_KEY;
				Authorization += ":";
				StringToSign = request.Method + "\n" + request.Headers.Get ("Content-MD5") + "\n";
				StringToSign += request.ContentType;
				StringToSign += "\n";
				/*
				StringToSign += DateTime.Now.ToString ();
				*/
				StringToSign += "\n";
				StringToSign += CanonicalizedUCloudHeaders (request.Headers);
				StringToSign += CanonicalizedResource (bucket, key); 
					break;
				default:
					break;
			}
			HMACSHA1 hmac = new HMACSHA1 (Encoding.ASCII.GetBytes (Config.UCLOUD_PRIVATE_KEY));
			Byte[] hashValue = hmac.ComputeHash(Encoding.UTF8.GetBytes(StringToSign));
			string Signature = Convert.ToBase64String (hashValue);
			return Authorization + Signature;
		}

		/// <summary>
		/// 为HttpClient请求签名
		/// </summary>
		public static string SignRequestForHttpClient(HttpRequestMessage request, Utils.RequestHeadType type, string bucket, string key)
		{
			string Authorization = string.Empty;
			string StringToSign = string.Empty;
			
			switch (type)
			{
				case Utils.RequestHeadType.HEAD_FIELD_CHECK:
					Authorization += "UCloud ";
					Authorization += Config.UCLOUD_PUBLIC_KEY;
					Authorization += ":";
					
					StringToSign = request.Method.Method + "\n";
					
					// Content-MD5
					string contentMd5 = "";
					if (request.Content?.Headers != null && request.Content.Headers.ContentMD5 != null)
					{
						contentMd5 = Convert.ToBase64String(request.Content.Headers.ContentMD5);
					}
					StringToSign += contentMd5 + "\n";
					
					// Content-Type
					string contentType = "";
					if (request.Content?.Headers?.ContentType != null)
					{
						contentType = request.Content.Headers.ContentType.ToString();
					}
					StringToSign += contentType + "\n";
					
					// Date（暂时留空）
					StringToSign += "\n";
					
					// Canonicalized UCloud Headers
					StringToSign += CanonicalizedUCloudHeadersForHttpClient(request);
					
					// Canonicalized Resource
					StringToSign += CanonicalizedResource(bucket, key);
					break;
					
				default:
					break;
			}
			
			HMACSHA1 hmac = new HMACSHA1(Encoding.ASCII.GetBytes(Config.UCLOUD_PRIVATE_KEY));
			byte[] hashValue = hmac.ComputeHash(Encoding.UTF8.GetBytes(StringToSign));
			string Signature = Convert.ToBase64String(hashValue);
			return Authorization + Signature;
		}

		
		// 处理UCloud自定义头
		// 需要为HttpClient分别扫描请求头和内容头
		private static string CanonicalizedUCloudHeadersForHttpClient(HttpRequestMessage request)
		{
			string canonicalizedUCloudHeaders = string.Empty;
			SortedDictionary<string, string> headerMap = new SortedDictionary<string, string>();
			
			// 检查请求头
			foreach (var header in request.Headers)
			{
				string headerKey = header.Key;
				if (headerKey.ToLower().StartsWith("x-ucloud-"))
				{
					string headerValue = string.Join(",", header.Value);
					if (headerMap.ContainsKey(headerKey))
					{
						headerMap[headerKey] += "," + headerValue;
					}
					else
					{
						headerMap.Add(headerKey, headerValue);
					}
				}
			}
			
			// 检查内容头
			if (request.Content?.Headers != null)
			{
				foreach (var header in request.Content.Headers)
				{
					string headerKey = header.Key;
					if (headerKey.ToLower().StartsWith("x-ucloud-"))
					{
						string headerValue = string.Join(",", header.Value);
						if (headerMap.ContainsKey(headerKey))
						{
							headerMap[headerKey] += "," + headerValue;
						}
						else
						{
							headerMap.Add(headerKey, headerValue);
						}
					}
				}
			}
			
			foreach (KeyValuePair<string, string> item in headerMap)
			{
				canonicalizedUCloudHeaders += (item.Key + ":" + item.Value + "\n");
			}
			
			return canonicalizedUCloudHeaders;
		}
	}
}
