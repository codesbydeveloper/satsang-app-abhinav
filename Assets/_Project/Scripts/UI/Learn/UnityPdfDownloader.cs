using System;
using System.Threading.Tasks;
using SatsangSpark.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace SatsangSpark.UI
{
    /// <summary>
    /// Downloads a PDF straight into a file with UnityWebRequest (no copy in memory), reporting the progress once a
    /// frame. The request is disposed before the file is used, so the file is closed. Never throws.
    /// </summary>
    public sealed class UnityPdfDownloader : IPdfDownloader
    {
        public async Task<bool> Download(string url, string path, Action<float> progress)
        {
            try
            {
                using (var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET))
                {
                    request.downloadHandler = new DownloadHandlerFile(path) { removeFileOnAbort = true };
                    request.timeout = LearnConfig.DownloadTimeoutSeconds;
                    var op = request.SendWebRequest();
                    while (!op.isDone)
                    {
                        progress?.Invoke(request.downloadProgress);
                        await Task.Yield();   // Unity's main-thread context: the next frame
                    }
                    bool ok = request.result == UnityWebRequest.Result.Success;
                    // Only a plain number reaches the log (never the request or the URL); development builds only.
                    long status = request.responseCode;
                    if (!ok) BootLog.Problem("Learn: PDF download failed (HTTP " + status + ")");
                    else progress?.Invoke(1f);
                    return ok;
                }
            }
            catch (Exception e)
            {
                BootLog.Problem("Learn: PDF download failed (" + e.GetType().Name + ")");
                return false;
            }
        }
    }
}
