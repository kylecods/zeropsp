namespace ZeroPsp.Sys
{
    /// <summary>
    /// Clean-room NID bindings for the PSP <c>sceGe_user</c> Graphics Engine library.
    /// </summary>
    /// <remarks>
    /// Provides EDRAM queries, GE display list queuing, stall address updates, synchronization, and callback registration.
    /// </remarks>
    [PspLibrary("sceGe_user", Flags = 0x4001)]
    public static unsafe partial class SceGeUser
    {
        #region Public Methods

        /// <summary>
        /// Synchronizes with all queued GE display lists.
        /// </summary>
        /// <param name="syncType">Synchronization mode (<c>0</c> = wait until done, <c>1</c> = poll status).</param>
        /// <returns>
        /// A GE drawing queue status code, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xB287BD61</c>.
        /// </remarks>
        [PspImport(Nid = 0xB287BD61u)]
        public static partial int sceGeDrawSync(int syncType);

        /// <summary>
        /// Returns the base pointer of PSP embedded video RAM (EDRAM).
        /// </summary>
        /// <returns>
        /// The base address of EDRAM (typically <c>0x04000000</c>).
        /// </returns>
        /// <remarks>
        /// NID <c>0xE47E40E4</c>.
        /// </remarks>
        [PspImport(Nid = 0xE47E40E4u)]
        public static partial void* sceGeEdramGetAddr();

        /// <summary>
        /// Returns the total size of PSP EDRAM in bytes (2 MiB on retail hardware).
        /// </summary>
        /// <returns>
        /// The EDRAM capacity in bytes.
        /// </returns>
        /// <remarks>
        /// NID <c>0x1F6752AD</c>.
        /// </remarks>
        [PspImport(Nid = 0x1F6752ADu)]
        public static partial uint sceGeEdramGetSize();

        /// <summary>
        /// Removes a previously queued GE display list.
        /// </summary>
        /// <param name="qid">Display list queue identifier returned by <see cref="sceGeListEnQueue"/>.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x5FB86AB0</c>.
        /// </remarks>
        [PspImport(Nid = 0x5FB86AB0u)]
        public static partial int sceGeListDeQueue(int qid);

        /// <summary>
        /// Enqueues a GE display list at the tail of the execution queue.
        /// </summary>
        /// <param name="list">Pointer to the start of the 16-byte aligned GE command list.</param>
        /// <param name="stall">Initial stall address pointer, or <see langword="null"/> if complete.</param>
        /// <param name="cbid">Callback UID returned by <see cref="sceGeSetCallback"/>, or <c>-1</c>.</param>
        /// <param name="arg">Optional <see cref="PspGeListArgs"/> pointer.</param>
        /// <returns>
        /// A non-negative queue identifier (<c>qid</c>) on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xAB49E76A</c>.
        /// </remarks>
        [PspImport(Nid = 0xAB49E76Au)]
        public static partial int sceGeListEnQueue(void* list, void* stall, int cbid, PspGeListArgs* arg);

        /// <summary>
        /// Enqueues a GE display list at the head of the execution queue.
        /// </summary>
        /// <param name="list">Pointer to the start of the 16-byte aligned GE command list.</param>
        /// <param name="stall">Initial stall address pointer, or <see langword="null"/> if complete.</param>
        /// <param name="cbid">Callback UID returned by <see cref="sceGeSetCallback"/>, or <c>-1</c>.</param>
        /// <param name="arg">Optional <see cref="PspGeListArgs"/> pointer.</param>
        /// <returns>
        /// A non-negative queue identifier (<c>qid</c>) on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x1C0D95A6</c>.
        /// </remarks>
        [PspImport(Nid = 0x1C0D95A6u)]
        public static partial int sceGeListEnQueueHead(void* list, void* stall, int cbid, PspGeListArgs* arg);

        /// <summary>
        /// Synchronizes with a specific queued GE display list.
        /// </summary>
        /// <param name="qid">Display list queue identifier.</param>
        /// <param name="syncType">Synchronization mode (<c>0</c> = wait until done, <c>1</c> = poll status).</param>
        /// <returns>
        /// A GE list status code, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x03444EB4</c>.
        /// </remarks>
        [PspImport(Nid = 0x03444EB4u)]
        public static partial int sceGeListSync(int qid, int syncType);

        /// <summary>
        /// Advances the stall address of an active GE display list.
        /// </summary>
        /// <param name="qid">Display list queue identifier.</param>
        /// <param name="stall">New stall address pointer.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xE0D68148</c>.
        /// </remarks>
        [PspImport(Nid = 0xE0D68148u)]
        public static partial int sceGeListUpdateStallAddr(int qid, void* stall);

        /// <summary>
        /// Registers signal and finish callbacks for GE display list execution.
        /// </summary>
        /// <param name="cb">Pointer to a <see cref="PspGeCallbackData"/> descriptor.</param>
        /// <returns>
        /// A non-negative callback UID on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0xA4FC06A4</c>.
        /// </remarks>
        [PspImport(Nid = 0xA4FC06A4u)]
        public static partial int sceGeSetCallback(PspGeCallbackData* cb);

        /// <summary>
        /// Unregisters a previously registered GE callback UID.
        /// </summary>
        /// <param name="cbid">Callback UID returned by <see cref="sceGeSetCallback"/>.</param>
        /// <returns>
        /// <c>0</c> on success, or a negative PSP error code.
        /// </returns>
        /// <remarks>
        /// NID <c>0x05DB22CE</c>.
        /// </remarks>
        [PspImport(Nid = 0x05DB22CEu)]
        public static partial int sceGeUnsetCallback(int cbid);

        #endregion
    }
}
