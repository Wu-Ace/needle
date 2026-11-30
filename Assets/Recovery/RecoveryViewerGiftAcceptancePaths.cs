using System;
using System.IO;
public static class RecoveryViewerGiftAcceptancePaths
{
    public static string RunId
    {
        get
        {
            var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-viewer-gifts-run");
            if(index<0||index+1>=args.Length)return "";
            string id=args[index+1];if(id.Length>48)return "";
            foreach(char c in id)if(!char.IsLetterOrDigit(c)&&c!='-')return "";
            return id;
        }
    }
    public static string SaveSuffix=>"../../../LocalSaves/ViewerGiftsTest"+(RunId.Length>0?"/"+RunId:"");
    public static bool IsIsolated(string path)=>path.EndsWith("ViewerGiftsTest",StringComparison.OrdinalIgnoreCase)||
        RunId.Length>0&&path.EndsWith(Path.Combine("ViewerGiftsTest",RunId),StringComparison.OrdinalIgnoreCase);
}
