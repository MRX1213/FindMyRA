class RdTaskSummary {
  const RdTaskSummary({
    required this.id,
    required this.title,
    required this.description,
    required this.status,
    required this.priority,
    this.dueAt,
    this.completedAt,
  });

  final String id;
  final String title;
  final String description;
  final String status;
  final String priority;
  final DateTime? dueAt;
  final DateTime? completedAt;

  RdTaskSummary copyWith({
    String? status,
    DateTime? completedAt,
  }) =>
      RdTaskSummary(
        id: id,
        title: title,
        description: description,
        status: status ?? this.status,
        priority: priority,
        dueAt: dueAt,
        completedAt: completedAt ?? this.completedAt,
      );

  factory RdTaskSummary.fromJson(Map<String, dynamic> json) => RdTaskSummary(
        id: json['id'] as String,
        title: json['title'] as String,
        description: json['description'] as String? ?? '',
        status: json['status'] as String,
        priority: json['priority'] as String? ?? 'Normal',
        dueAt: json['dueAt'] == null
            ? null
            : DateTime.parse(json['dueAt'] as String),
        completedAt: json['completedAt'] == null
            ? null
            : DateTime.parse(json['completedAt'] as String),
      );
}
