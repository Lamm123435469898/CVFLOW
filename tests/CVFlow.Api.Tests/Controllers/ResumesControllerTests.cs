using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Api.Controllers;
using CVFlow.Application.Resumes;
using CVFlow.Application.Resumes.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Controllers;

public class ResumesControllerTests
{
    [Theory]
    [InlineData(false, true, 503)]
    [InlineData(true, true, 202)]
    [InlineData(false, false, 400)]
    public async Task Upload_SeparatesUnconfirmedPersistenceFromKnownRejection(bool accepted, bool uncertain, int status)
    {
        var service = new Mock<IUploadResumeService>();
        service.Setup(x => x.UploadAsync(It.IsAny<Guid>(), It.IsAny<IEnumerable<UploadResumeRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<UploadResumeResult>
            {
                new() { OriginalFileName = "synthetic-a.pdf", Accepted = accepted },
                new() { OriginalFileName = "synthetic-b.pdf", Accepted = false, OutcomeUnconfirmed = uncertain }
            });
        var file = new FormFile(new MemoryStream(new byte[] { 1 }), 0, 1, "files", "synthetic.pdf");
        var response = Assert.IsAssignableFrom<ObjectResult>(await new ResumesController(service.Object).Upload(Guid.NewGuid(), new List<IFormFile> { file }, default));
        Assert.Equal(status, response.StatusCode);
        var rows = Assert.IsType<List<UploadResumeResult>>(response.Value);
        Assert.Equal(uncertain, rows[1].OutcomeUnconfirmed);
    }
    [Fact]
    public async Task Upload_DisposesOpenedStreams_EvenWhenServiceThrows()
    {
        var service = new Mock<IUploadResumeService>();
        service.Setup(x => x.UploadAsync(It.IsAny<Guid>(), It.IsAny<IEnumerable<UploadResumeRequest>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("synthetic-failure"));
        var first = new MemoryStream(new byte[] { 1 }); var second = new MemoryStream(new byte[] { 2 });
        var files = new[] { first, second }.Select(stream =>
        {
            var file = new Mock<IFormFile>(); file.Setup(x => x.FileName).Returns("synthetic.pdf");
            file.Setup(x => x.OpenReadStream()).Returns(stream); return file.Object;
        }).ToList();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ResumesController(service.Object).Upload(Guid.NewGuid(), files, default));
        Assert.False(first.CanRead); Assert.False(second.CanRead);
    }

    [Fact]
    public async Task Upload_OverCountLimit_DoesNotOpenStreamsOrCallService()
    {
        var service = new Mock<IUploadResumeService>(MockBehavior.Strict);
        var file = new Mock<IFormFile>(MockBehavior.Strict);
        var result = await new ResumesController(service.Object).Upload(Guid.NewGuid(), Enumerable.Repeat(file.Object, 11).ToList(), default);
        Assert.IsType<BadRequestObjectResult>(result);
        service.VerifyNoOtherCalls(); file.VerifyNoOtherCalls();
    }
    private readonly Mock<IUploadResumeService> _uploadServiceMock;
    private readonly ResumesController _controller;

    public ResumesControllerTests()
    {
        _uploadServiceMock = new Mock<IUploadResumeService>();
        _controller = new ResumesController(_uploadServiceMock.Object);
    }

    [Fact]
    public async Task Upload_NoFiles_ReturnsBadRequest()
    {
        var jobId = Guid.NewGuid();

        // Act
        var result = await _controller.Upload(jobId, new List<IFormFile>(), CancellationToken.None);

        // Assert
        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task Upload_SingleValidFile_ReturnsAccepted()
    {
        var jobId = Guid.NewGuid();
        var fileMock = new Mock<IFormFile>();
        fileMock.Setup(f => f.FileName).Returns("test.pdf");
        fileMock.Setup(f => f.OpenReadStream()).Returns(new MemoryStream());

        _uploadServiceMock.Setup(s => s.UploadAsync(jobId, It.IsAny<IEnumerable<UploadResumeRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<UploadResumeResult>
            {
                new UploadResumeResult { OriginalFileName = "test.pdf", Accepted = true }
            });

        // Act
        var result = await _controller.Upload(jobId, new List<IFormFile> { fileMock.Object }, CancellationToken.None);

        // Assert
        var accepted = Assert.IsType<AcceptedResult>(result);
        var value = accepted.Value as List<UploadResumeResult>;
        Assert.NotNull(value);
        Assert.True(value!.First().Accepted);
    }

    [Fact]
    public async Task Upload_AllFailed_ReturnsBadRequest()
    {
        var jobId = Guid.NewGuid();
        var fileMock = new Mock<IFormFile>();
        fileMock.Setup(f => f.FileName).Returns("test.exe");
        fileMock.Setup(f => f.OpenReadStream()).Returns(new MemoryStream());

        _uploadServiceMock.Setup(s => s.UploadAsync(jobId, It.IsAny<IEnumerable<UploadResumeRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<UploadResumeResult>
            {
                new UploadResumeResult { OriginalFileName = "test.exe", Accepted = false, Error = "Unsupported" }
            });

        // Act
        var result = await _controller.Upload(jobId, new List<IFormFile> { fileMock.Object }, CancellationToken.None);

        // Assert
        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var value = badRequest.Value as List<UploadResumeResult>;
        Assert.NotNull(value);
        Assert.False(value!.First().Accepted);
    }

    [Fact]
    public async Task Upload_JobNotFound_ReturnsNotFound()
    {
        // Arrange
        var jobId = Guid.NewGuid();
        var fileMock = new Mock<IFormFile>();
        fileMock.Setup(f => f.FileName).Returns("test.pdf");
        fileMock.Setup(f => f.OpenReadStream()).Returns(new MemoryStream());

        _uploadServiceMock.Setup(s => s.UploadAsync(jobId, It.IsAny<IEnumerable<UploadResumeRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((List<UploadResumeResult>?)null);

        // Act
        var result = await _controller.Upload(jobId, new List<IFormFile> { fileMock.Object }, CancellationToken.None);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }
}
