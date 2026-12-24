using Titan.Core.Mind;

namespace Titan.Tests;

public class SpokenTests
{
    [Theory]
    [InlineData("कैपकट में स्प्लिट करो","cap.edit")]
    [InlineData("ऑर्डर जाँचो","order.review")]
    [InlineData("कार्ट में पहला जोड़ो","shop.pick")]
    [InlineData("connect whatsapp","browser.open")]
    [InlineData("कर्सर Save पर ले जाओ","pointer.find")]
    [InlineData("order tea from swiggy","shop.search")]
    [InlineData("टाइटन, यूट्यूब ओपन करो।", "app.open")]
    [InlineData("यूट्यूब खोल दो।", "app.open")]
    [InlineData("Open YouTube.", "app.open")]
    [InlineData("यु ट्यूब खोलो", "app.open")]
    [InlineData("यूट्यूब पर गाना चलाओ", "youtube")]
    [InlineData("मेरे लिए YouTube पर कोई भी एक पोपलर सुंजलाओ,", "youtube")]
    [InlineData("कोई भी सुरंचलाओ जो पोपलर सुरंगो,", "youtube")]
    [InlineData("एक गाना चलाओ", "youtube")]
    [InlineData("सॉन्ग चलाओ", "youtube")]
    [InlineData("YouTube par Arijit Singh chalao", "youtube")]
    [InlineData("यूट्यूब पर अरिजीत सिंह सर्च करो", "search")]
    [InlineData("यूट्यूब, खोलो,", "app.open")]
    [InlineData("यूट्यूब। खालो।", "app.open")]
    [InlineData("यूट्यूब योपन करो।", "app.open")]
    [InlineData("क्या आप मुझे सुन सकते हैं?", "hearing")]
    [InlineData("मेरे साथ बात करो", "chat.local")]
    [InlineData("हेलो", "greeting")]
    [InlineData("तुम्रा क्या नाम है?", "identity")]
    [InlineData("अमेज़न पर जूते दिखाओ", "shop.search")]
    [InlineData("स्विगी से पिज़्ज़ा ऑर्डर करो", "shop.search")]
    [InlineData("व्हाट्सएप पर अमित को मैसेज करो कि हेलो", "message.prepare")]
    [InlineData("कैपकट में वीडियो एडिट करो", "edit.start")]
    [InlineData("फोटो एडिट करो", "edit.start")]
    [InlineData("API", "settings.page")]
    [InlineData("हिस्ट्री दिखाओ", "settings.page")]
    public void Local_commands(string words, string expected) => Assert.Equal(expected, Router.Read(words)?.Name);

    [Fact]
    public void Repeat_noise_does_not_dispatch()
    {
        Assert.Equal("", Titan.Voice.Whisper.CommandText("open open open open"));
        Assert.Equal("हेलो", Titan.Voice.Whisper.CommandText("हेलो, हेलो, हेलो।"));
        Assert.Equal("language.hi", Router.Read(Titan.Voice.Whisper.CommandText("क्या तुम हिंदी बोल सतते हो?"))?.Name);
    }

    [Fact]
    public void Does_not_open_YouTube_inside_a_draft()
    {
        var draft = Router.Read("व्हाट्सएप पर अमित को मैसेज करो कि यूट्यूब खोलो");
        Assert.Equal("message.prepare", draft?.Name);
        Assert.Equal("यूट्यूब खोलो", draft!["body"]);
        Assert.NotEqual("youtube", Router.Read("यूट्यूब पर कुछ मत चलाओ")?.Name);
    }
}
