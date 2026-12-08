using Xunit;

// 文件型测试共用测试输出目录下的 Data/ Image/ B50/（被测代码按 BaseDirectory 找数据），
// 并行跑会互相踩文件，统一串行。
[assembly: CollectionBehavior(DisableTestParallelization = true)]