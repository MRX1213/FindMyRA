class SupplyItem {
  const SupplyItem({
    required this.id,
    required this.name,
    required this.description,
    required this.maximumQuantity,
  });

  final String id;
  final String name;
  final String description;
  final int maximumQuantity;

  factory SupplyItem.fromJson(Map<String, dynamic> json) => SupplyItem(
        id: json['id'] as String,
        name: json['name'] as String,
        description: json['description'] as String? ?? '',
        maximumQuantity: json['defaultMaximumQuantity'] as int? ?? 1,
      );
}

class SupplyRequestDraft {
  const SupplyRequestDraft({required this.quantities, this.notes = ''});

  final Map<String, int> quantities;
  final String notes;

  Map<String, dynamic> toJson() => {
        'items': quantities.entries
            .where((entry) => entry.value > 0)
            .map((entry) => {
                  'supplyItemId': entry.key,
                  'quantity': entry.value,
                })
            .toList(),
        'notes': notes.trim().isEmpty ? null : notes.trim(),
      };
}

class SupplyRequestSummary {
  const SupplyRequestSummary({
    required this.id,
    required this.status,
    required this.createdAt,
    required this.items,
    this.notes,
  });

  final String id;
  final String status;
  final DateTime createdAt;
  final List<SupplyRequestLine> items;
  final String? notes;

  factory SupplyRequestSummary.fromJson(Map<String, dynamic> json) =>
      SupplyRequestSummary(
        id: json['id'] as String,
        status: json['status'] as String,
        createdAt: DateTime.parse(json['createdAt'] as String),
        items: ((json['items'] as List<dynamic>?) ?? const [])
            .map((item) =>
                SupplyRequestLine.fromJson(item as Map<String, dynamic>))
            .toList(),
        notes: json['notes'] as String?,
      );
}

class SupplyRequestLine {
  const SupplyRequestLine({required this.name, required this.quantity});

  final String name;
  final int quantity;

  factory SupplyRequestLine.fromJson(Map<String, dynamic> json) =>
      SupplyRequestLine(
        name: (json['name'] ?? json['supplyItemName']) as String,
        quantity: json['quantity'] as int,
      );
}
