using System;
using System.Collections.Generic;
using P2XMLEditor.Core;
using P2XMLEditor.GameData.VirtualMachineElements.Abstract;
using P2XMLEditor.GameData.VirtualMachineElements.Interfaces;
using P2XMLEditor.Helper;
using P2XMLEditor.Parsing.RawData;

#pragma warning disable CS8618

namespace P2XMLEditor.GameData.VirtualMachineElements;

/// <summary>
/// A developer annotation from the editor's comment store (demo only — Release and Alpha strip it).
/// It hangs off the element it comments on via <see cref="Parent"/>, which is usually a graph node
/// (Branch, State, Reply, Graph, Speech, Talking). That target can be gone — the demo cut content
/// its comments outlived — so the raw id is kept alongside the resolved element and either may be
/// null. <see cref="Author"/> and <see cref="NotifyTargets"/> are editor user ids in their own id
/// space (no name registry ships with the data); <see cref="ReplyTo"/> threads replies onto an
/// earlier comment.
/// </summary>
public class UserComment(ulong id) : VmElement(id), IFiller<RawUserCommentData> {
	public string CommentText { get; set; }
	public ulong Author { get; set; }
	public string CreationTime { get; set; } // kept raw: the corpus mixes "dd.MM.yyyy" and "M/d/yyyy"
	public string TextColor { get; set; }    // "R G B", kept raw
	public bool Hidden { get; set; }
	public bool Active { get; set; }
	public List<ulong> NotifyTargets { get; set; } = [];

	public VmElement? Parent { get; set; }
	public ulong? ParentRawId { get; set; }

	public UserComment? ReplyTo { get; set; }
	public ulong? ReplyToRawId { get; set; }

	public void FillFromRawData(RawUserCommentData data, VirtualMachine vm) {
		CommentText = data.CommentText;
		Author = data.AuthorUserGuid;
		CreationTime = data.CreationTime;
		TextColor = data.TextColor;
		Hidden = data.Hidden;
		Active = data.Active;
		NotifyTargets = data.NotifyTargets ?? [];

		ParentRawId = data.ParentId;
		Parent = data.ParentId.HasValue ? vm.GetNullableElement(data.ParentId.Value) : null;

		ReplyToRawId = data.ReplayCommentToId;
		ReplyTo = data.ReplayCommentToId.HasValue
			? vm.GetNullableElement(data.ReplayCommentToId.Value) as UserComment
			: null;
	}

	public static VmElement New(VirtualMachine vm, ulong id, VmElement parent) =>
		throw new NotImplementedException();
}
