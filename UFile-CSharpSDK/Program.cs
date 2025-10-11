using System;
using System.IO;
using System.Net;
using System.Threading;

namespace UFileCSharpSDK
{
	class MainClass
	{
		public static void Main (string[] args)
        {
            string bucket = "bucket name";
            string key = "key name within bucket namespace";
            string originFile = "file location to be uploaded";
            string saveFile = "file location to be saved";

            {
                //demo for putting file
                Console.WriteLine("uploading...please wait");
                Proxy.PutFileV2(bucket, key, originFile);
                Console.WriteLine(string.Format("put {0} {1} success", bucket, key));
            }
            
            
            {
                //demo for getting file
                Console.WriteLine("downloading...please wait");
                FileStream stream = new FileStream(saveFile, FileMode.Create);
                Proxy.GetFile(bucket, key, stream);
                stream.Close();
                Console.WriteLine(string.Format("get {0} {1} success", bucket, key));
            }
            
            {
                //demo for deleting file
                Console.WriteLine("deleting...please wait");
                Proxy.DeleteFileV2(bucket, key);
                Console.WriteLine(string.Format("delete {0} {1} success", bucket, key));
            }
            
            {
                //demo for multi uploading file
                Console.WriteLine("uploading...please wait");
                Proxy.MultiUploader muploader = new Proxy.MultiUploader(bucket, key, originFile);
                muploader.MInit();
                muploader.MUpload(-1);
                muploader.MFinish();
                Console.WriteLine(string.Format("mupload {0} {1} success", bucket, key));
            }
            
            {
                //demo for multi uploading file, check etag
                Console.WriteLine("uploading...please wait");
                Proxy.MultiUploader muploader = new Proxy.MultiUploader(bucket, key, originFile);
                string local_etag = Utils.CalcEtag(originFile);
                muploader.MInit();
                muploader.MUpload(-1);
                muploader.CheckEtag(local_etag, originFile);
                muploader.MFinish();
                Console.WriteLine(string.Format("mupload {0} {1} success", bucket, key));
            }
            
            {
                //demo for multi uploading file manually
                Console.WriteLine("uploading...please wait");
                Proxy.MultiUploader muploader = new Proxy.MultiUploader(bucket, key, originFile);
                muploader.MInit();
            
                bool finish = false;
                for (long part = 0; part < 100000; ++part)
                {
                    if (muploader.IfLastPart()) finish = true;
                    muploader.MUpload(part);
                    if (finish) break;
                }
                muploader.MFinish();
                Console.WriteLine(string.Format("mupload {0} {1} success", bucket, key));
            }

            {
                //demo for MultiUploaderV2 - basic upload
                Console.WriteLine("MultiUploaderV2 uploading...please wait");
                Proxy.MultiUploaderV2 muploaderV2 = new Proxy.MultiUploaderV2(bucket, key + "-v2", originFile);
                muploaderV2.MInit();
                muploaderV2.MUpload(-1);
                muploaderV2.MFinish();
                Console.WriteLine(string.Format("MultiUploaderV2 mupload {0} {1} success", bucket, key + "-v2"));
            }

            {
                //demo for MultiUploaderV2 with ETag validation
                Console.WriteLine("MultiUploaderV2 with ETag validation uploading...please wait");
                Proxy.MultiUploaderV2 muploaderV2 = new Proxy.MultiUploaderV2(bucket, key + "-v2-etag", originFile);
                string local_etag = Utils.CalcEtag(originFile);
                muploaderV2.MInit();
                muploaderV2.MUpload(-1);
                muploaderV2.CheckEtag(local_etag, originFile);
                muploaderV2.MFinish();
                Console.WriteLine(string.Format("MultiUploaderV2 with ETag mupload {0} {1} success", bucket, key + "-v2-etag"));
            }

            {
                //demo for MultiUploaderV2 manual part upload
                Console.WriteLine("MultiUploaderV2 manual upload...please wait");
                Proxy.MultiUploaderV2 muploaderV2 = new Proxy.MultiUploaderV2(bucket, key + "-v2-manual", originFile);
                muploaderV2.MInit();

                bool finish = false;
                for (long part = 0; part < 100000; ++part)
                {
                    if (muploaderV2.IfLastPart()) finish = true;
                    muploaderV2.MUpload(part);
                    if (finish) break;
                }
                muploaderV2.MFinish();
                Console.WriteLine(string.Format("MultiUploaderV2 manual mupload {0} {1} success", bucket, key + "-v2-manual"));
            }

            int sleep = 100 * 1000;
            Console.WriteLine(string.Format("finish demo, wait {0} seconds and exit...you can close this windows", sleep / 1000));
            Thread.Sleep(sleep);
        }
	}
}
