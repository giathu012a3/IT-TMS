using System.Text;
using ItTms.Models.Entities;
using ItTms.Models.Enums;
using ItTms.Services;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace ItTms.Tests;

public class SecurityHardeningTests
{
    private static IFormFile CreateFormFile(string fileName, byte[] content, string contentType = "application/octet-stream")
    {
        var stream = new MemoryStream(content);
        return new FormFile(stream, 0, content.Length, "attachment", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    [Fact]
    public async Task FileUploadValidator_AcceptsValidPngMagicBytes_AndMapsServerMime()
    {
        var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00 };
        var file = CreateFormFile("screenshot.png", pngBytes, "application/evil");

        var result = await FileUploadValidator.ValidateAndGetSafeMimeAsync(file);

        Assert.True(result.IsSuccess);
        Assert.Equal("image/png", result.Value);
    }

    [Fact]
    public async Task FileUploadValidator_RejectsExeDisguisedAsPng()
    {
        var peBytes = new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00 };
        var file = CreateFormFile("fake.png", peBytes, "image/png");

        var result = await FileUploadValidator.ValidateAndGetSafeMimeAsync(file);

        Assert.False(result.IsSuccess);
        Assert.Equal("UPLOAD_SIGNATURE_MISMATCH", result.Error.Code);
    }

    [Fact]
    public async Task FileUploadValidator_RejectsHtmlAndExecutableExtensions()
    {
        var html = CreateFormFile("xss.html", Encoding.UTF8.GetBytes("<script>alert(1)</script>"), "text/html");
        var exe = CreateFormFile("run.exe", new byte[] { 0x4D, 0x5A, 0x00, 0x00 }, "application/octet-stream");

        var htmlRes = await FileUploadValidator.ValidateAndGetSafeMimeAsync(html);
        var exeRes = await FileUploadValidator.ValidateAndGetSafeMimeAsync(exe);

        Assert.False(htmlRes.IsSuccess);
        Assert.Equal("UPLOAD_EXT_BLOCKED", htmlRes.Error.Code);
        Assert.False(exeRes.IsSuccess);
        Assert.Equal("UPLOAD_EXT_BLOCKED", exeRes.Error.Code);
    }

    [Fact]
    public void User_SecurityStampRotatesOnSensitiveChanges_AndLockoutTriggersAtMaxAttempts()
    {
        var user = User.Create("staff.test", "staff@corp.local", "hash1234", "Staff Test", UserRole.Staff, "IT").Value;
        var initialStamp = user.SecurityStamp;

        user.ChangeRole(UserRole.Leader);
        Assert.NotEqual(initialStamp, user.SecurityStamp);

        var stampAfterRole = user.SecurityStamp;
        user.UpdatePassword("hash5678");
        Assert.NotEqual(stampAfterRole, user.SecurityStamp);

        var stampAfterPass = user.SecurityStamp;
        user.Deactivate(operatingAdminId: 99);
        Assert.NotEqual(stampAfterPass, user.SecurityStamp);

        var stampAfterDeactivate = user.SecurityStamp;
        user.Activate();
        Assert.NotEqual(stampAfterDeactivate, user.SecurityStamp);

        var now = new DateTime(2026, 12, 17, 3, 0, 0, DateTimeKind.Utc);
        for (int i = 0; i < User.MaxFailedLoginAttempts; i++)
        {
            user.RecordFailedLogin(now);
        }

        Assert.True(user.IsLockedOut(now.AddMinutes(5)));
        Assert.False(user.IsLockedOut(now.AddMinutes(16)));

        user.ResetFailedLogins();
        Assert.False(user.IsLockedOut(now));
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("bad user")]
    [InlineData("admin/../../evil")]
    public void User_Create_RejectsInvalidUsernamePattern(string badUsername)
    {
        var result = User.Create(badUsername, "valid@corp.local", "hash1234", "User", UserRole.User);
        Assert.False(result.IsSuccess);
        Assert.Equal("USER_USERNAME_INVALID", result.Error.Code);
    }
}
