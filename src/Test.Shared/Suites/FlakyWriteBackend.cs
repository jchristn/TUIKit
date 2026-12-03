namespace Test.Shared.Suites
{
    using System;
    using System.IO;
    using TUIKit;
    using TUIKit.Terminal;

    /// <summary>
    /// A test backend over <see cref="HeadlessBackend"/> whose next write can be made to fail, for checking how
    /// the renderer recovers from a write that never reached the terminal. Not thread-safe.
    /// </summary>
    public sealed class FlakyWriteBackend : ITerminalBackend
    {
        private readonly HeadlessBackend _Inner;

        /// <summary>
        /// Initializes a new instance over an interactive headless backend.
        /// </summary>
        /// <param name="width">Columns. Must be positive.</param>
        /// <param name="height">Rows. Must be positive.</param>
        public FlakyWriteBackend(int width, int height)
        {
            _Inner = new HeadlessBackend(width, height);
        }

        /// <summary>
        /// Gets or sets a value indicating whether the next <see cref="Write"/> throws <see cref="IOException"/>
        /// instead of writing. Cleared by that write. Defaults to false.
        /// </summary>
        public bool FailNextWrite { get; set; }

        /// <inheritdoc/>
        public TerminalCapabilities Capabilities
        {
            get { return _Inner.Capabilities; }
        }

        /// <inheritdoc/>
        public Size Size
        {
            get { return _Inner.Size; }
        }

        /// <inheritdoc/>
        public bool IsInteractive
        {
            get { return _Inner.IsInteractive; }
        }

        /// <inheritdoc/>
        public void Start()
        {
            _Inner.Start();
        }

        /// <inheritdoc/>
        /// <exception cref="IOException">Thrown once after <see cref="FailNextWrite"/> is set.</exception>
        public void Write(string data)
        {
            if (FailNextWrite)
            {
                FailNextWrite = false;
                throw new IOException("Simulated terminal write failure.");
            }

            _Inner.Write(data);
        }

        /// <inheritdoc/>
        public void Flush()
        {
            _Inner.Flush();
        }

        /// <inheritdoc/>
        public int ReadInput(byte[] buffer, int offset, int count)
        {
            return _Inner.ReadInput(buffer, offset, count);
        }

        /// <inheritdoc/>
        public void Stop()
        {
            _Inner.Stop();
        }

        /// <summary>
        /// Returns and clears everything written so far.
        /// </summary>
        /// <returns>The written text. Never null.</returns>
        public string TakeOutput()
        {
            return _Inner.TakeOutput();
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _Inner.Dispose();
        }
    }
}
