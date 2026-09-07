class ChatMessage {
  const ChatMessage({
    required this.id,
    required this.body,
    required this.senderDisplayName,
    required this.senderId,
    required this.createdAt,
    this.editedAt,
  });

  final String id;
  final String body;
  final String senderDisplayName;
  final String senderId;
  final DateTime createdAt;
  final DateTime? editedAt;

  factory ChatMessage.fromJson(Map<String, dynamic> json) => ChatMessage(
        id: json['id'] as String? ?? '',
        body: json['body'] as String,
        senderDisplayName: json['senderDisplayName'] as String? ?? 'Resident',
        senderId: json['senderId'] as String? ?? '',
        createdAt: DateTime.parse(json['createdAt'] as String),
        editedAt: json['editedAt'] == null
            ? null
            : DateTime.parse(json['editedAt'] as String),
      );
}

class ConversationSummary {
  const ConversationSummary({
    required this.id,
    required this.title,
    required this.type,
    required this.canManageMembers,
    this.sectionId,
    this.lastMessage,
  });

  final String id;
  final String title;
  final String type;
  final String? sectionId;
  final bool canManageMembers;
  final ChatMessage? lastMessage;

  bool get isGroup => type != 'Direct' && type != 'RaDirect';

  factory ConversationSummary.fromJson(Map<String, dynamic> json) =>
      ConversationSummary(
        id: json['id'] as String,
        title: json['title'] as String? ??
            (json['type'] == 'Direct' || json['type'] == 'RaDirect'
                ? 'Direct message'
                : 'Group chat'),
        type: json['type'] as String,
        sectionId: json['sectionId'] as String?,
        canManageMembers: json['canManageMembers'] as bool? ?? false,
        lastMessage: json['lastMessage'] == null
            ? null
            : ChatMessage.fromJson(json['lastMessage'] as Map<String, dynamic>),
      );
}

class SectionGroupOption {
  const SectionGroupOption({
    required this.id,
    required this.name,
    required this.residenceHallId,
    required this.residenceHallName,
  });

  final String id;
  final String name;
  final String residenceHallId;
  final String residenceHallName;

  String get label => '$residenceHallName · $name';

  factory SectionGroupOption.fromJson(Map<String, dynamic> json) =>
      SectionGroupOption(
        id: json['id'] as String,
        name: json['name'] as String,
        residenceHallId: json['residenceHallId'] as String,
        residenceHallName: json['residenceHallName'] as String,
      );
}

class SectionGroupOptions {
  const SectionGroupOptions({
    required this.canCreateGroup,
    required this.activeGroupCount,
    required this.sections,
    this.groupLimit,
  });

  final bool canCreateGroup;
  final int activeGroupCount;
  final int? groupLimit;
  final List<SectionGroupOption> sections;

  factory SectionGroupOptions.fromJson(Map<String, dynamic> json) =>
      SectionGroupOptions(
        canCreateGroup: json['canCreateGroup'] as bool,
        activeGroupCount: json['activeGroupCount'] as int,
        groupLimit: json['groupLimit'] as int?,
        sections: (json['sections'] as List<dynamic>? ?? const [])
            .map((item) => SectionGroupOption.fromJson(
                  item as Map<String, dynamic>,
                ))
            .toList(),
      );
}

class RaOption {
  const RaOption({required this.id, required this.displayName});
  final String id;
  final String displayName;

  factory RaOption.fromJson(Map<String, dynamic> json) => RaOption(
        id: json['id'] as String,
        displayName: json['displayName'] as String,
      );
}

class RaHallOption {
  const RaHallOption(
      {required this.id, required this.name, required this.eligibleRas});
  final String id;
  final String name;
  final List<RaOption> eligibleRas;

  factory RaHallOption.fromJson(Map<String, dynamic> json) => RaHallOption(
        id: json['id'] as String,
        name: json['name'] as String,
        eligibleRas: (json['eligibleRas'] as List<dynamic>? ?? const [])
            .map((item) => RaOption.fromJson(item as Map<String, dynamic>))
            .toList(),
      );
}

class RaCollaborationOptions {
  const RaCollaborationOptions(
      {required this.halls, required this.directTargets});
  final List<RaHallOption> halls;
  final List<RaOption> directTargets;

  factory RaCollaborationOptions.fromJson(Map<String, dynamic> json) =>
      RaCollaborationOptions(
        halls: (json['halls'] as List<dynamic>? ?? const [])
            .map((item) => RaHallOption.fromJson(item as Map<String, dynamic>))
            .toList(),
        directTargets: (json['directTargets'] as List<dynamic>? ?? const [])
            .map((item) => RaOption.fromJson(item as Map<String, dynamic>))
            .toList(),
      );
}

class GroupMember {
  const GroupMember({
    required this.id,
    required this.displayName,
    required this.role,
    this.isModerator = false,
    this.canRemove = false,
  });

  final String id;
  final String displayName;
  final String role;
  final bool isModerator;
  final bool canRemove;

  factory GroupMember.fromJson(Map<String, dynamic> json) => GroupMember(
        id: json['id'] as String,
        displayName: json['displayName'] as String,
        role: json['role'] as String,
        isModerator: json['isModerator'] as bool? ?? false,
        canRemove: json['canRemove'] as bool? ?? false,
      );
}

class GroupRoster {
  const GroupRoster({
    required this.id,
    required this.sectionId,
    required this.title,
    required this.members,
    required this.eligibleStudents,
    this.type = 'SectionGroup',
  });

  final String id;
  final String? sectionId;
  final String title;
  final List<GroupMember> members;
  final List<GroupMember> eligibleStudents;
  final String type;

  factory GroupRoster.fromJson(Map<String, dynamic> json) => GroupRoster(
        id: json['id'] as String,
        type: json['type'] as String? ?? 'SectionGroup',
        sectionId: json['sectionId'] as String?,
        title: json['title'] as String? ?? 'Group chat',
        members: (json['members'] as List<dynamic>? ?? const [])
            .map((item) => GroupMember.fromJson(item as Map<String, dynamic>))
            .toList(),
        eligibleStudents: (json['eligibleStudents'] as List<dynamic>? ??
                const [])
            .map((item) => GroupMember.fromJson(item as Map<String, dynamic>))
            .toList(),
      );
}
