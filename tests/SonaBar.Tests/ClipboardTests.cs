using System.Windows.Forms;
using SonaBar.WindowsIntegration;
using Xunit;

namespace SonaBar.Tests;
[CollectionDefinition("Desktop clipboard",DisableParallelization=true)]
public sealed class ClipboardCollection { }
[Collection("Desktop clipboard")]
public sealed class ClipboardTests
{
    [Fact]
    public void ClipboardRoundTripsTextHtmlRtfImageAndFileList()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try
            {
                original=clipboard.Capture();
                var data=new DataObject();data.SetData(DataFormats.UnicodeText,"SonaBar clipboard integration test");data.SetData(DataFormats.Html,"<html><body><b>SonaBar</b></body></html>");data.SetData(DataFormats.Rtf,@"{\rtf1\ansi SonaBar}");data.SetData(DataFormats.FileDrop,new[]{@"C:\SonaBar-clipboard-test.txt"});
                using var bitmap=new System.Drawing.Bitmap(2,2);bitmap.SetPixel(0,0,System.Drawing.Color.Green);data.SetImage(bitmap);
                clipboard.Restore(data);var saved=clipboard.Capture();Assert.Equal(@"{\rtf1\ansi SonaBar}",((System.Windows.Forms.IDataObject)saved).GetData(DataFormats.Rtf,false));var sequence=clipboard.SetText("temporary transcription");clipboard.RestoreIfUnchanged(saved,sequence);
                var restored=Clipboard.GetDataObject()!;
                Assert.Equal("SonaBar clipboard integration test",ClipboardPublisher.ReadUnicodeText());Assert.Equal("<html><body><b>SonaBar</b></body></html>",ClipboardPublisher.ReadRichText(DataFormats.Html));Assert.Equal(@"{\rtf1\ansi SonaBar}",ClipboardPublisher.ReadRichText(DataFormats.Rtf));Assert.Equal(new[]{@"C:\SonaBar-clipboard-test.txt"}, ClipboardPublisher.ReadFiles());
                using var image=ClipboardPublisher.ReadBitmap();Assert.NotNull(image);Assert.Equal(2,image.Width);Assert.Equal(System.Drawing.Color.Green.ToArgb(),image.GetPixel(0,0).ToArgb());
            }
            catch(Exception error){failure=error;}
            finally{if(original is not null)clipboard.Restore(original);}
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();Assert.True(thread.Join(TimeSpan.FromSeconds(20)));if(failure is not null)throw new InvalidOperationException("Clipboard integration failed",failure);
    }
    [Fact]
    public void RichClipboardPreservationSurvivesRepeatedDictations()
    {
        for(var repetition=0;repetition<20;repetition++) ClipboardRoundTripsTextHtmlRtfImageAndFileList();
    }
    [Fact]
    public void ExternalRichClipboardBytesSurviveCaptureAndRestore()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var writer=new ClipboardService();var reader=new ClipboardService();var original=writer.Capture();
            try
            {
                var data=new DataObject();data.SetText("plain text",TextDataFormat.UnicodeText);
                data.SetData(DataFormats.Rtf,@"{\rtf1\ansi formatted text}");
                data.SetData(DataFormats.Html,"<b>formatted text</b>");
                writer.Restore(data);
                var snapshot=reader.Capture();
                var sequence=reader.SetText("dictation");reader.RestoreIfUnchanged(snapshot,sequence);
                Assert.Equal("plain text",ClipboardPublisher.ReadUnicodeText());
                Assert.Equal(@"{\rtf1\ansi formatted text}",ClipboardPublisher.ReadRichText(DataFormats.Rtf));
                Assert.Equal("<b>formatted text</b>",ClipboardPublisher.ReadRichText(DataFormats.Html));
            }
            catch(Exception error){failure=error;}
            finally{writer.Restore(original);}
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));if(failure is not null)throw failure;
    }
    [Fact]
    public void ClipboardRestorationDoesNotOverwriteNewUserCopy()
    {
        Exception? failure=null;var thread=new Thread(()=>
        {
            var clipboard=new ClipboardService();DataObject? original=null;
            try{original=clipboard.Capture();clipboard.SetText("before");var saved=clipboard.Capture();var sequence=clipboard.SetText("dictation");clipboard.SetText("new user copy");clipboard.RestoreIfUnchanged(saved,sequence);Assert.Equal("new user copy",clipboard.Text());}
            catch(Exception error){failure=error;}finally{if(original is not null)clipboard.Restore(original);}
        });thread.SetApartmentState(ApartmentState.STA);thread.Start();Assert.True(thread.Join(TimeSpan.FromSeconds(20)));if(failure is not null)throw failure;
    }
}
