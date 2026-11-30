using Xunit;

// KorloLog 等静态 Sink 会被多个测试类读写，关闭测试集并行避免互相覆盖
[assembly: CollectionBehavior(DisableTestParallelization = true)]
